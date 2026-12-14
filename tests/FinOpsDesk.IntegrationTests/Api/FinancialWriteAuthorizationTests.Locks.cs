using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using System.Text.Json;

using FinOpsDesk.Modules.Access.Application;
using FinOpsDesk.Modules.Access.Infrastructure.Persistence;

using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinOpsDesk.IntegrationTests.Api;

public sealed partial class FinancialWriteAuthorizationTests
{
    [Fact]
    public async Task Release_check_distinguishes_an_open_transaction_a_held_lock_and_session_reuse()
    {
        Guid organizationId = Guid.NewGuid();
        LockTrace locks = new(_fixture.ConnectionString);
        await using SqlConnection writer = new(_fixture.ConnectionString);
        await writer.OpenAsync();
        await using SqlTransaction transaction = (SqlTransaction)await writer.BeginTransactionAsync();
        await locks.RecordAsync(writer, transaction, organizationId, "S");

        Task CheckAsync() => locks.AssertOrganizationLockReleasedAsync(organizationId, expectedSharedTransactions: 1);

        // A successful exclusive probe cannot rule out a transaction that owns no application lock.
        var open = await Assert.ThrowsAsync<Xunit.Sdk.TrueException>(CheckAsync);
        Assert.Contains("Participant transaction still active. Exclusive probe=0", open.Message, StringComparison.Ordinal);

        Assert.Equal(0, await AcquireAsync(writer, transaction, organizationId, "Shared", 0));
        var blocked = await Assert.ThrowsAsync<Xunit.Sdk.TrueException>(CheckAsync);
        Assert.Contains("Organization lock still unavailable. Exclusive probe=-1", blocked.Message, StringComparison.Ordinal);
        await transaction.RollbackAsync();

        // Same SPID and database, different transaction and organization.
        await using SqlTransaction other = (SqlTransaction)await writer.BeginTransactionAsync();
        LockSnapshot reused = await locks.AssertOrganizationLockReleasedAsync(organizationId, expectedSharedTransactions: 1);
        Assert.Contains(reused.Sessions, s => s.Session == writer.ServerProcessId && s.OpenTransactions == 1);
        Assert.DoesNotContain(reused.Locks, row => row.Session == writer.ServerProcessId);

        Assert.Equal(0, await AcquireAsync(writer, other, Guid.NewGuid(), "Exclusive", 0));
        await CheckAsync();
        await other.RollbackAsync();
    }

    [Fact]
    public async Task Waiter_check_rejects_an_unrelated_waiter_even_on_the_same_resource()
    {
        Guid organizationId = Guid.NewGuid();
        LockTrace locks = new(_fixture.ConnectionString);
        await using SqlConnection blocker = new(_fixture.ConnectionString);
        await using SqlConnection other = new(_fixture.ConnectionString);
        await using SqlConnection writer = new(_fixture.ConnectionString);
        await blocker.OpenAsync();
        await other.OpenAsync();
        await writer.OpenAsync();
        await using SqlTransaction exclusive = (SqlTransaction)await blocker.BeginTransactionAsync();
        await using SqlTransaction unrelated = (SqlTransaction)await other.BeginTransactionAsync();
        await using SqlTransaction intended = (SqlTransaction)await writer.BeginTransactionAsync();
        Assert.Equal(0, await AcquireAsync(blocker, exclusive, organizationId, "Exclusive", 0));
        Participant holder = await locks.RecordAsync(blocker, exclusive, organizationId, "X");
        Participant expected = await locks.RecordAsync(writer, intended, organizationId, "S");
        await locks.RecordAsync(other, unrelated, organizationId, "S");
        Task<int> waiting = AcquireAsync(other, unrelated, organizationId, "Shared", 10_000);
        int result;
        try
        {
            LockSnapshot snapshot = await locks.WaitForApplicationWaiterAsync(organizationId, holderMode: "X");
            // Evaluate the same live lock rows for the writer that has not requested the lock yet.
            LockSnapshot forWriter = snapshot with { Participants = [holder, expected] };
            Assert.False(forWriter.HasWaiter(organizationId, holderMode: "X"), forWriter.Describe());
            Assert.False(waiting.IsCompleted);
        }
        finally
        {
            await exclusive.RollbackAsync();
            result = await waiting;
        }

        Assert.Equal(1, result);
        await unrelated.RollbackAsync();
        await intended.RollbackAsync();
    }

    private sealed class LockTrace(string connectionString)
    {
        private readonly ConcurrentQueue<Participant> _participants = new();

        public void ObserveAuthorization(IServiceCollection services)
        {
            services.RemoveAll<IOrganizationFinancialAuthorization>();
            services.AddScoped<OrganizationFinancialAuthorization>();
            services.AddScoped(provider => Observe(provider.GetRequiredService<OrganizationFinancialAuthorization>()));
        }

        public IOrganizationFinancialAuthorization Observe(IOrganizationFinancialAuthorization inner)
            => new ObservedAuthorization(this, inner);

        private sealed class ObservedAuthorization(LockTrace trace, IOrganizationFinancialAuthorization inner)
            : IOrganizationFinancialAuthorization
        {
            public async Task AuthorizeSharedAsync(
                DbConnection connection,
                DbTransaction transaction,
                FinancialCommitIdentity identity,
                string permission,
                CancellationToken cancellationToken)
            {
                await trace.RecordAsync(connection, transaction, identity.OrganizationId, "S", cancellationToken);
                await inner.AuthorizeSharedAsync(connection, transaction, identity, permission, cancellationToken);
            }

            public async Task AcquireExclusiveAsync(
                DbConnection connection,
                DbTransaction transaction,
                Guid organizationId,
                CancellationToken cancellationToken)
            {
                await trace.RecordAsync(connection, transaction, organizationId, "X", cancellationToken);
                await inner.AcquireExclusiveAsync(connection, transaction, organizationId, cancellationToken);
            }
        }

        public async Task<Participant> RecordAsync(
            DbConnection connection,
            DbTransaction transaction,
            Guid organizationId,
            string mode,
            CancellationToken cancellationToken = default)
        {
            await using DbCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT DB_ID(), @@SPID, CURRENT_TRANSACTION_ID()";
            await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
            Assert.True(await reader.ReadAsync(cancellationToken));
            Participant participant = new(organizationId, mode, reader.GetInt16(0), reader.GetInt16(1), reader.GetInt64(2));
            _participants.Enqueue(participant);
            return participant;
        }

        private SqlConnection CreateObserver()
            => new(new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);

        public async Task<LockSnapshot> WaitForApplicationWaiterAsync(Guid organizationId, string holderMode)
        {
            // Stop before the ten-second application lock timeout can remove the waiter.
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(8));
            await using SqlConnection observer = CreateObserver();
            LockSnapshot? last = null;
            try
            {
                await observer.OpenAsync(timeout.Token);
                while (!timeout.IsCancellationRequested)
                {
                    last = await ReadAsync(observer, timeout.Token);
                    if (last.HasWaiter(organizationId, holderMode))
                    {
                        return last;
                    }
                }
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                // Report the last complete observation, even if a DMV read was cancelled.
            }

            last ??= new LockSnapshot(_participants.ToArray());
            throw new TimeoutException($"No matching holder ({holderMode}) and waiter. {last.Describe()}");
        }

        public async Task<LockSnapshot> AssertOrganizationLockReleasedAsync(Guid organizationId, int expectedSharedTransactions)
        {
            // Check before another pooled connection can reset a participant. Never poll for cleanup.
            await using SqlConnection observer = CreateObserver();
            await observer.OpenAsync();
            LockSnapshot snapshot = await ReadAsync(observer, CancellationToken.None);
            await using SqlTransaction probe = (SqlTransaction)await observer.BeginTransactionAsync();
            int result;
            try
            {
                result = await AcquireAsync(observer, probe, organizationId, "Exclusive", 0);
            }
            finally
            {
                if (probe.Connection is not null)
                {
                    await probe.RollbackAsync();
                }
            }

            Participant[] participants = snapshot.Participants.Where(p => p.OrganizationId == organizationId).ToArray();
            string evidence = $"Exclusive probe={result}. {snapshot.Describe()}";
            Assert.True(result >= 0, "Organization lock still unavailable. " + evidence);
            int shared = participants.Where(p => p.Mode == "S").Select(p => p.Transaction).Distinct().Count();
            Assert.True(shared == expectedSharedTransactions, $"Expected {expectedSharedTransactions} shared transactions, got {shared}. " + evidence);
            Assert.True(participants.All(p => !snapshot.ActiveTransactions.Contains(p.Transaction)), "Participant transaction still active. " + evidence);
            return snapshot;
        }

        private async Task<LockSnapshot> ReadAsync(SqlConnection observer, CancellationToken cancellationToken)
        {
            Participant[] participants = _participants.ToArray();
            // Resource descriptions contain only a prefix and a hash. Compare within this snapshot,
            // without printing resource names or deriving them from a truncated organization ID.
            await using SqlCommand command = new(
                """
                SELECT DB_ID(), request_session_id, request_owner_id, request_owner_type, request_mode, request_status,
                       DENSE_RANK() OVER (ORDER BY resource_description COLLATE Latin1_General_100_BIN2,
                                                  resource_associated_entity_id, resource_lock_partition)
                FROM sys.dm_tran_locks
                WHERE resource_database_id = DB_ID() AND resource_type = N'APPLICATION';

                SELECT s.session_id, s.open_transaction_count, t.transaction_id
                FROM sys.dm_exec_sessions s
                LEFT JOIN sys.dm_tran_session_transactions t ON t.session_id = s.session_id
                WHERE s.database_id = DB_ID() AND s.session_id <> @@SPID AND s.open_transaction_count > 0;

                SELECT transaction_id FROM sys.dm_tran_active_transactions
                WHERE transaction_id IN (SELECT value FROM OPENJSON(@transactions) WITH (value bigint '$'));
                """,
                observer);
            command.Parameters.Add("@transactions", SqlDbType.NVarChar, -1).Value =
                JsonSerializer.Serialize(participants.Select(p => p.Transaction));
            LockSnapshot snapshot = new(participants);
            await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                snapshot.Locks.Add(new LockRow(
                    reader.GetInt16(0), reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetInt64(2),
                    reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetInt64(6)));
            }

            Assert.True(await reader.NextResultAsync(cancellationToken));
            while (await reader.ReadAsync(cancellationToken))
            {
                snapshot.Sessions.Add(new OpenSession(reader.GetInt16(0), reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetInt64(2)));
            }

            Assert.True(await reader.NextResultAsync(cancellationToken));
            while (await reader.ReadAsync(cancellationToken))
            {
                snapshot.ActiveTransactions.Add(reader.GetInt64(0));
            }

            return snapshot;
        }
    }

    private sealed record Participant(Guid OrganizationId, string Mode, int Database, int Session, long Transaction);

    private sealed record OpenSession(int Session, int OpenTransactions, long? Transaction);

    private sealed record LockRow(int Database, int Session, long? OwnerId, string Owner, string Mode, string Status, long Resource)
    {
        public bool Matches(Participant participant, string status)
            => Database == participant.Database && Session == participant.Session && Owner == "TRANSACTION"
                && OwnerId == participant.Transaction && Mode == participant.Mode && Status == status;
    }

    private sealed record LockSnapshot(Participant[] Participants)
    {
        public List<LockRow> Locks { get; } = [];
        public List<OpenSession> Sessions { get; } = [];
        public List<long> ActiveTransactions { get; } = [];

        public bool HasWaiter(Guid organizationId, string holderMode)
        {
            // The idempotency lookup precedes the write and can use a different session.
            string waiterMode = holderMode == "S" ? "X" : "S";
            Participant? holder = Participants.LastOrDefault(p => p.OrganizationId == organizationId && p.Mode == holderMode);
            Participant? waiter = Participants.LastOrDefault(p => p.OrganizationId == organizationId && p.Mode == waiterMode);
            return holder is not null && waiter is not null && holder.Session != waiter.Session
                && Locks.Any(grant => grant.Matches(holder, "GRANT")
                    && Locks.Any(wait => wait.Matches(waiter, "WAIT") && wait.Resource == grant.Resource));
        }

        public string Describe()
        {
            IEnumerable<string> expected = Participants.Select(p => $"{p.Mode} DB={p.Database} SPID={p.Session} tx={p.Transaction}");
            return $"Participants=[{string.Join(", ", expected)}] APPLICATION=[{string.Join(", ", Locks)}] "
                + $"open sessions=[{string.Join(", ", Sessions)}] active participant transactions=[{string.Join(", ", ActiveTransactions)}]";
        }
    }
}