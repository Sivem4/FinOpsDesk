import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { afterEach, describe, expect, it, vi } from 'vitest';

import { cookieNavLinks } from '../auth/cookie-navigation';
import { AppShell } from './AppShell';

function compactViewport() {
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: query.includes('max-width'),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
  }));
}

const navigation = () => screen.getByRole('navigation', { name: 'Main' });
const button = (name: string) => screen.getByRole('button', { name });

describe('AppShell', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('marks the active JWT link on filtered addresses and after a link selection', async () => {
    const user = userEvent.setup();
    const logout = vi.fn();
    const replace = vi.fn();
    render(
      <MemoryRouter initialEntries={['/review-cases?status=Open&page=2']}>
        <AppShell onLogout={logout} onReplace={replace}>Workspace</AppShell>
      </MemoryRouter>,
    );

    const links = within(navigation()).getAllByRole('link');
    expect(links.map((link) => [link.textContent, link.getAttribute('href')])).toEqual([
      ['Invoices', '/invoices'],
      ['Bank transactions', '/bank-transactions'],
      ['Imports', '/imports'],
      ['Reconciliation', '/reconciliation'],
      ['Allocation history', '/allocations'],
      ['Operations', '/dashboard'],
      ['Review cases', '/review-cases'],
      ['Allocation disputes', '/allocation-disputes'],
    ]);
    expect(screen.getByRole('link', { current: 'page' })).toHaveAccessibleName('Review cases');
    await user.click(screen.getByRole('link', { name: 'Bank transactions' }));
    expect(screen.getByRole('link', { current: 'page' })).toHaveAccessibleName('Bank transactions');
    expect(screen.getByRole('main')).toHaveFocus();
    await user.click(button('Replace token'));
    await user.click(button('Log out'));
    expect(replace).toHaveBeenCalledTimes(1);
    expect(logout).toHaveBeenCalledTimes(1);
  });

  it('uses only current cookie capabilities, including an empty catalog', () => {
    const shell = (capabilities: string[]) => (
      <MemoryRouter initialEntries={['/invoices']}>
        <AppShell onLogout={vi.fn()} links={cookieNavLinks(capabilities)}>Workspace</AppShell>
      </MemoryRouter>
    );
    const view = render(shell(['invoices.read']));
    expect(screen.getByRole('link', { current: 'page' })).toHaveAccessibleName('Invoices');
    view.rerender(shell(['review-cases.read']));
    expect(screen.getAllByRole('link').map((link) => link.textContent)).toEqual(['Operations', 'Review cases']);
    expect(screen.queryByRole('link', { current: 'page' })).not.toBeInTheDocument();
    view.rerender(shell([]));
    expect(screen.queryByRole('link')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Replace token' })).not.toBeInTheDocument();
    expect(button('Log out')).toBeVisible();
  });

  it('dismisses the compact menu with Escape and moves focus to the selected page', async () => {
    compactViewport();
    const user = userEvent.setup();
    render(
      <MemoryRouter initialEntries={['/imports']}>
        <AppShell onLogout={vi.fn()} onReplace={vi.fn()}>Workspace</AppShell>
      </MemoryRouter>,
    );
    const opener = button('Open navigation');
    expect(screen.queryByRole('link')).not.toBeInTheDocument();
    await user.tab();
    expect(opener).toHaveFocus();
    await user.keyboard('{Enter}');
    expect(within(navigation()).getByRole('link', { current: 'page' })).toHaveAccessibleName('Imports');
    expect(button('Replace token')).toBeVisible();
    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('navigation')).not.toBeInTheDocument());
    expect(opener).toHaveFocus();

    await user.click(opener);
    await user.click(within(navigation()).getByRole('link', { name: 'Reconciliation' }));
    expect(screen.queryByRole('link')).not.toBeInTheDocument();
    expect(screen.getByRole('main')).toHaveFocus();
    expect(within(screen.getByRole('banner')).getByText('Reconciliation')).toBeVisible();
  });

  it('returns focus to the same trigger when Enter selects the active compact link', async () => {
    compactViewport();
    const user = userEvent.setup();
    render(
      <MemoryRouter initialEntries={['/review-cases?status=Open']}>
        <AppShell onLogout={vi.fn()}>Workspace</AppShell>
      </MemoryRouter>,
    );

    const opener = button('Open navigation');
    await user.click(opener);
    const current = within(navigation()).getByRole('link', { current: 'page' });
    expect(current).toHaveAccessibleName('Review cases');
    current.focus();
    await user.keyboard('{Enter}');
    await waitFor(() => expect(screen.queryByRole('navigation')).not.toBeInTheDocument());
    expect(opener).toHaveFocus();
  });

  it('offers one compact cookie logout and no token replacement', async () => {
    compactViewport();
    const user = userEvent.setup();
    const logout = vi.fn();
    render(
      <MemoryRouter initialEntries={['/invoices']}>
        <AppShell onLogout={logout} links={cookieNavLinks(['invoices.read'])}>Workspace</AppShell>
      </MemoryRouter>,
    );
    await user.click(button('Open navigation'));
    expect(screen.getByRole('link')).toHaveAccessibleName('Invoices');
    expect(screen.queryByRole('button', { name: 'Replace token' })).not.toBeInTheDocument();
    await user.click(button('Log out'));
    expect(logout).toHaveBeenCalledTimes(1);
    await waitFor(() => expect(screen.queryByRole('navigation')).not.toBeInTheDocument());
  });
});
