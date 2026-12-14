FROM mcr.microsoft.com/mssql/server:2022-CU22-ubuntu-22.04@sha256:db9a8fe3098b7e8bbde41106bdc7caee942e97124e5fdb71b872ca208de3092d

USER root
COPY deploy/compose/sql-entrypoint.sh /opt/finopsdesk/sql-entrypoint
COPY deploy/compose/sql-ready.sh /opt/finopsdesk/sql-ready
COPY deploy/compose/sql-histories.sh /opt/finopsdesk/sql-histories
RUN chmod 0755 /opt/finopsdesk/sql-entrypoint /opt/finopsdesk/sql-ready /opt/finopsdesk/sql-histories
USER mssql
ENTRYPOINT ["/opt/finopsdesk/sql-entrypoint"]
CMD ["/opt/mssql/bin/sqlservr"]
