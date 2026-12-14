import { QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { afterEach, describe, expect, it, vi } from 'vitest';

import type { CookieSessionFields } from '../../shared/api/session-store';
import { queryClient } from '../../shared/api/query-client';
import { sessionStore } from '../../shared/api/session-store';
import { server } from '../../test/server';
import { ReadOnlyReconciliationPage } from './ReadOnlyReconciliationPage';

afterEach(() => {
  vi.unstubAllEnvs();
});

describe('read-only reconciliation', () => {
  it('preserves exact and smart amounts without offering writes to a reader', async () => {
    const user = userEvent.setup();
    vi.stubEnv('VITE_AUTH_MODE', 'cookie');
    sessionStore.replaceCookieSession(cookieSession(), true);
    const pair = {
      invoiceId: '11111111-1111-4111-8111-111111111111',
      bankTransactionId: '22222222-2222-4222-8222-222222222222',
    };
    const amount = { amount: 0.0001, currency: 'PLN' };
    server.use(
      http.get('/api/matches', () => HttpResponse.json({
        algorithmVersion: 'exact-1',
        exactMatches: [{ ...pair, amount, normalizedReference: 'INV1', reason: 'ExactReferenceCurrencyAndOpenAmount' }],
        ambiguousGroups: [], unmatched: [], ineligible: [],
      })),
      http.get('/api/matches/smart', () => HttpResponse.json({
        algorithmVersion: 'smart-1', advisory: true, truncated: false, coverageLimited: false,
        suggestions: [{
          ...pair, rank: 1, score: 70, scoreScale: 'points', contested: false, exactMatchAmbiguous: false,
          invoiceOutstanding: amount, bankTransactionUnapplied: { amount: 30, currency: 'PLN' }, suggestedAmount: amount,
          signals: [{ code: 'ReferenceExact', points: 70 }, { code: 'AmountDiffers', points: 0 }],
        }],
      })),
    );
    render(
      <QueryClientProvider client={queryClient}>
        <ReadOnlyReconciliationPage />
      </QueryClientProvider>,
    );

    expect(await screen.findByRole('columnheader', { name: 'Amount' })).toBeVisible();
    expect(screen.getByRole('cell', { name: '0.0001 PLN' })).toBeVisible();
    expect(screen.queryByRole('button', { name: 'Confirm allocation' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Smart' }));
    expect(await screen.findByRole('columnheader', { name: 'Suggested' })).toBeVisible();
    expect(screen.getByRole('columnheader', { name: 'Outstanding' })).toBeVisible();
    expect(screen.getByRole('columnheader', { name: 'Unapplied' })).toBeVisible();
    expect(screen.getAllByRole('cell', { name: '0.0001 PLN' })).toHaveLength(2);
    expect(screen.getByRole('cell', { name: '30.00 PLN' })).toBeVisible();
    expect(screen.queryByRole('columnheader', { name: 'Action' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Allocate/ })).not.toBeInTheDocument();
  });

  it('refreshes a rate-limited read manually', async () => {
    const user = userEvent.setup();
    let calls = 0;
    vi.stubEnv('VITE_AUTH_MODE', 'cookie');
    sessionStore.replaceCookieSession(cookieSession(), true);
    server.use(http.get('/api/matches', () => {
      calls += 1;
      return HttpResponse.json(
        { title: 'Too many requests.', status: 429, code: 'finopsdesk.rate_limit.exceeded' },
        { status: 429, headers: calls === 1 ? { 'Retry-After': 'Mon, 09 Nov 2099 21:00:00 GMT' } : undefined },
      );
    }));

    render(
      <QueryClientProvider client={queryClient}>
        <ReadOnlyReconciliationPage />
      </QueryClientProvider>,
    );

    expect(await screen.findByText(/wait about/)).toBeVisible();
    expect(calls).toBe(1);
    await user.click(screen.getByRole('button', { name: 'Try again' }));
    expect(await screen.findByText(/asked to wait before loading matches again/)).toBeVisible();
    expect(calls).toBe(2);
  });
});

function cookieSession(): CookieSessionFields {
  return {
    authenticated: true,
    csrfToken: 'csrf-session',
    issuer: 'https://issuer.example',
    subject: 'oidc-operator',
    displayName: 'Ada Operator',
    expiresAt: null,
    organizations: [],
    activeOrganization: {
      organizationId: 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',
      displayName: 'North Ledger',
    },
    authorization: 'verified',
    capabilities: ['reconciliation.read'],
  };
}
