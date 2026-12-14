import { createTheme } from '@mui/material/styles';

export const theme = createTheme({
  palette: {
    mode: 'light',
    primary: { main: '#0f3d4c' },
    background: { default: '#f4f7f8', paper: '#fff' },
    text: { primary: '#172e37', secondary: '#4c626b' },
    divider: '#d8e2e5',
    success: { main: '#176847' },
    warning: { main: '#905000' },
    error: { main: '#b32632' },
    info: { main: '#125e86' },
    action: {
      hover: 'rgba(15, 61, 76, 0.045)',
      selected: 'rgba(15, 61, 76, 0.10)',
      disabled: '#64747b',
      disabledBackground: '#e5ebed',
    },
  },
  focusVisible: true,
  typography: {
    fontFamily: '"Segoe UI", "Helvetica Neue", sans-serif',
    h4: { fontSize: '1.625rem', lineHeight: 1.25, fontWeight: 600 },
    h5: { fontSize: '1.25rem', lineHeight: 1.35, fontWeight: 600 },
    h6: { fontSize: '1.125rem', lineHeight: 1.4, fontWeight: 600 },
    subtitle1: { fontSize: '1rem', fontWeight: 600 },
    subtitle2: { fontWeight: 600 },
    body1: { fontSize: '0.875rem', lineHeight: 20 / 14 },
    body2: { fontSize: '0.875rem', lineHeight: 20 / 14 },
    button: { textTransform: 'none', fontWeight: 600, lineHeight: 1.4 },
  },
  components: {
    MuiTypography: {
      styleOverrides: { root: { overflowWrap: 'break-word' } },
    },
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: {
        root: { overflowWrap: 'anywhere' },
        sizeMedium: { minHeight: 40 },
        sizeSmall: { minHeight: 32 },
      },
    },
    MuiToggleButtonGroup: {
      defaultProps: { size: 'small' },
    },
    MuiTextField: {
      defaultProps: { size: 'small' },
    },
    MuiFormHelperText: {
      styleOverrides: {
        root: ({ theme }) => ({
          ...theme.typography.body2,
          marginInline: theme.spacing(0.5),
          overflowWrap: 'anywhere',
        }),
      },
    },
    MuiFormLabel: {
      styleOverrides: { root: { fontSize: '1rem', lineHeight: 1.5 } },
    },
    MuiFormControlLabel: {
      styleOverrides: { label: { fontSize: '1rem', lineHeight: 1.5 } },
    },
    MuiInputBase: {
      styleOverrides: { root: { fontSize: '1rem' } },
    },
    MuiAlert: {
      styleOverrides: {
        root: ({ theme }) => ({
          padding: theme.spacing(0.5, 1.5),
          [theme.breakpoints.down('sm')]: { flexWrap: 'wrap' },
        }),
        message: { minWidth: 0, overflowWrap: 'anywhere', flex: '1 1 14rem' },
        action: { maxWidth: '100%', flexWrap: 'wrap' },
      },
    },
    MuiPaper: {
      styleOverrides: {
        elevation1: ({ theme }) => ({
          border: `1px solid ${theme.palette.divider}`,
          boxShadow: '0 1px 2px rgba(15, 61, 76, 0.04)',
        }),
      },
    },
    MuiTableCell: {
      styleOverrides: {
        root: ({ theme }) => ({
          ...theme.typography.body2,
          '& .MuiButton-root': {
            minHeight: 32,
            width: 'max-content',
            maxWidth: '16rem',
            textAlign: 'start',
          },
        }),
        sizeSmall: ({ theme }) => ({ padding: theme.spacing(0.75, 1.5) }),
        head: { fontWeight: 600, backgroundColor: '#edf3f5' },
        alignRight: { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' },
      },
    },
    MuiTablePagination: {
      styleOverrides: {
        toolbar: { flexWrap: 'wrap', justifyContent: 'flex-end' },
        spacer: { flexBasis: 0 },
      },
    },
    MuiTooltip: {
      styleOverrides: {
        tooltip: ({ theme }) => ({ ...theme.typography.body2 }),
      },
    },
  },
  shape: { borderRadius: 8 },
});
