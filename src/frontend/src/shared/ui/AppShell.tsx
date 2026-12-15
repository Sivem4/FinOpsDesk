import {
  AppBar,
  Box,
  Button,
  Divider,
  Drawer,
  GlobalStyles,
  IconButton,
  ListItemButton,
  Stack,
  SvgIcon,
  Toolbar,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Link, matchPath, useLocation } from 'react-router';

type Destination = { to: string; label: string };

const jwtLinks: readonly Destination[] = [
  { to: '/invoices', label: 'Invoices' },
  { to: '/bank-transactions', label: 'Bank transactions' },
  { to: '/imports', label: 'Imports' },
  { to: '/reconciliation', label: 'Reconciliation' },
  { to: '/allocations', label: 'Allocation history' },
  { to: '/dashboard', label: 'Operations' },
  { to: '/review-cases', label: 'Review cases' },
  { to: '/allocation-disputes', label: 'Allocation disputes' },
];

const icons: Record<string, string> = {
  '/invoices': 'M5 3h10l4 4v14H5z M14 3v6h5 M9 13h6 M9 17h4',
  '/bank-transactions': 'M3 8l9-5 9 5H3z M6 11v6 M12 11v6 M18 11v6 M3 20h18',
  '/imports': 'M12 3v12 M7 10l5 5 5-5 M4 15v5h16v-5',
  '/reconciliation': 'M3 7h17l-4-4 M21 17H4l4 4 M9 12l2 2 4-5',
  '/allocations': 'M4 10a8 8 0 1 1 1 7 M4 5v5h5 M12 8v5l3 2',
  '/dashboard': 'M3 4h7v7H3z M14 4h7v4h-7z M3 15h7v5H3z M14 12h7v8h-7z',
  '/review-cases': 'M4 6h4l2-2h10v15H4z M8 12l3 3 5-6',
  '/allocation-disputes': 'M3 4h18v13H9l-5 4v-4H3z M12 7v4 M12 14h.01',
};

const frameWidth = 2240;
const toolbarHeight = 'max(64px, 3.5rem)';

function Navigation({ links, current, onSelect }: {
  links: readonly Destination[];
  current?: Destination;
  onSelect?: () => void;
}) {
  return (
    <Stack component="nav" aria-label="Main" spacing={0.5} sx={{ p: 1.5 }}>
      {links.map((link) => (
        <ListItemButton
          key={link.to}
          component={Link}
          to={link.to}
          aria-current={link === current ? 'page' : undefined}
          selected={link === current}
          onClick={onSelect}
          sx={{
            borderRadius: 1,
            minHeight: 44,
            gap: 1.5,
            px: 1,
            color: 'text.secondary',
            overflowWrap: 'anywhere',
            '&.Mui-selected': {
              color: 'primary.main',
              fontWeight: 600,
              boxShadow: (theme) => `inset 3px 0 ${theme.palette.primary.main}`,
            },
            '&:focus-visible': { outline: '2px solid currentColor', outlineOffset: 2 },
          }}
        >
          <SvgIcon fontSize="small">
            <path d={icons[link.to]} fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinejoin="round" strokeLinecap="round" />
          </SvgIcon>
          {link.label}
        </ListItemButton>
      ))}
    </Stack>
  );
}

type AccountProps = {
  onLogout: () => void;
  onReplace?: () => void;
};

function AccountActions({ onLogout, onReplace, onSelect }: AccountProps & { onSelect?: () => void }) {
  return (
    <Stack direction="row" useFlexGap spacing={1} sx={{ flexWrap: 'wrap' }}>
      {onReplace && (
        <Button color="inherit" onClick={() => { onSelect?.(); onReplace(); }}>
          Replace token
        </Button>
      )}
      <Button color="inherit" onClick={() => { onSelect?.(); onLogout(); }}>
        Log out
      </Button>
    </Stack>
  );
}

function CompactNavigation({ links, current, ...account }: AccountProps & {
  links: readonly Destination[];
  current?: Destination;
}) {
  const { key } = useLocation();
  const [openedAt, setOpenedAt] = useState<string | null>(null);
  const open = openedAt === key;
  const close = () => setOpenedAt(null);

  // Close on history changes without replacing the button that MUI restores focus to.
  if (openedAt !== null && !open) {
    setOpenedAt(null);
  }

  return (
    <>
      <IconButton
        color="inherit"
        aria-label="Open navigation"
        aria-expanded={open}
        aria-controls={open ? 'workspace-navigation' : undefined}
        onClick={() => setOpenedAt(key)}
      >
        <SvgIcon><path d="M3 5h18v2H3zm0 6h18v2H3zm0 6h18v2H3z" /></SvgIcon>
      </IconButton>
      <Drawer
        key={key}
        open={open}
        onClose={close}
        slotProps={{
          paper: {
            id: 'workspace-navigation',
            'aria-label': 'Navigation',
            sx: { width: '20rem', maxWidth: '100%' },
          },
        }}
      >
        <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', p: 1.5 }}>
          <Typography variant="h6" component="span">FinOpsDesk</Typography>
          <IconButton aria-label="Close navigation" onClick={close}>
            <SvgIcon><path d="M5 5l14 14M19 5L5 19" stroke="currentColor" strokeWidth="2" /></SvgIcon>
          </IconButton>
        </Stack>
        <Divider />
        <Navigation links={links} current={current} onSelect={close} />
        <Box sx={{ mt: 'auto', p: 1.5, borderTop: 1, borderColor: 'divider', color: 'primary.main' }}>
          <AccountActions {...account} onSelect={close} />
        </Box>
      </Drawer>
    </>
  );
}

export function AppShell({
  children,
  links = jwtLinks,
  ...account
}: AccountProps & {
  children: ReactNode;
  links?: readonly Destination[];
}) {
  const location = useLocation();
  const theme = useTheme();
  const compact = useMediaQuery(theme.breakpoints.down('lg'));
  const current = links.find((link) => matchPath(link.to, location.pathname));
  const content = useRef<HTMLElement>(null);
  const previous = useRef(location.pathname);
  const header = useRef<HTMLElement>(null);
  const sidebar = useRef<HTMLDivElement>(null);
  const navigationFocused = useRef(false);

  useEffect(() => {
    const bar = header.current;
    const main = content.current;
    if (!bar || !main || typeof ResizeObserver === 'undefined') return;

    const observer = new ResizeObserver(() => {
      main.style.setProperty('--toolbar-height', `${bar.offsetHeight}px`);
    });
    observer.observe(bar);
    return () => observer.disconnect();
  }, []);

  useEffect(() => {
    if (!navigationFocused.current || document.activeElement !== document.body) return;

    const target = compact
      ? header.current?.querySelector('button')
      : sidebar.current?.querySelector<HTMLElement>('[aria-current="page"]');
    (target ?? content.current)?.focus({ preventScroll: true });
  }, [compact]);

  const navigationEvents = {
    onFocus: () => { navigationFocused.current = true; },
    onBlur: () => { navigationFocused.current = false; },
  };

  useEffect(() => {
    if (previous.current !== location.pathname) {
      previous.current = location.pathname;
      content.current?.focus({ preventScroll: true });
      if (window.scrollY > 0) window.scrollTo(0, 0);
    }
  }, [location.pathname]);

  return (
    <Box sx={{ minHeight: '100vh', bgcolor: 'background.default' }}>
      {/* Let MUI lock the root and compensate once when a modal hides the scrollbar. */}
      <GlobalStyles styles={{ html: { overflowY: 'scroll' } }} />
      <AppBar ref={header} {...navigationEvents} position="sticky" color="primary" elevation={0}>
        <Toolbar sx={{ width: '100%', maxWidth: frameWidth, mx: 'auto', gap: 1.5, '&&': { minHeight: toolbarHeight } }}>
          {compact && (
            <CompactNavigation links={links} current={current} {...account} />
          )}
          <Box sx={{ minWidth: 0, flexGrow: 1, overflowWrap: 'anywhere' }}>
            <Typography variant={compact && current ? 'body2' : 'h6'} component="div">
              FinOpsDesk
            </Typography>
            {compact && current && <Typography variant="subtitle1" component="div">{current.label}</Typography>}
          </Box>
          {!compact && <AccountActions {...account} />}
        </Toolbar>
      </AppBar>
      <Box
        sx={{
          maxWidth: frameWidth,
          mx: 'auto',
          display: 'grid',
          gridTemplateColumns: !compact && links.length ? 'min(13rem, 27vw) minmax(0, 1fr)' : 'minmax(0, 1fr)',
        }}
      >
        {!compact && links.length > 0 && (
          <Box ref={sidebar} {...navigationEvents} sx={{ bgcolor: 'background.paper', borderRight: 1, borderColor: 'divider' }}>
            <Box sx={{ position: 'sticky', top: toolbarHeight, height: `calc(100dvh - ${toolbarHeight})`, overflowY: 'auto' }}>
              <Navigation links={links} current={current} />
            </Box>
          </Box>
        )}
        <Stack
          component="main"
          ref={content}
          tabIndex={-1}
          spacing={2}
          sx={{
            minWidth: 0,
            p: { xs: 2, sm: 3, xl: 4 },
            '& :is(a, button, input, select, textarea, [tabindex], [id])': {
              scrollMarginTop: `var(--toolbar-height, ${toolbarHeight})`,
            },
          }}
        >
          {children}
        </Stack>
      </Box>
    </Box>
  );
}
