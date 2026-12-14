import { Box } from '@mui/material';
import { alpha } from '@mui/material/styles';

type StatusTone = 'neutral' | 'info' | 'success' | 'warning';

export function StatusLabel({ children, tone = 'neutral' }: { children: string; tone?: StatusTone }) {
  return (
    <Box
      component="span"
      sx={(theme) => {
        const color = tone === 'neutral' ? theme.palette.text.secondary : theme.palette[tone].main;
        return {
          display: 'inline-block',
          color,
          bgcolor: alpha(color, 0.08),
          borderInlineStart: `3px solid ${color}`,
          px: 1,
          py: 0.25,
          fontWeight: 600,
          whiteSpace: 'nowrap',
        };
      }}
    >
      {children}
    </Box>
  );
}
