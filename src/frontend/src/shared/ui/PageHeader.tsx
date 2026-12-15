import { Stack, Typography } from '@mui/material';
import type { ReactNode } from 'react';

export function PageHeader({ title, description, actions }: {
  title: string;
  description?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <Stack component="header" spacing={1}>
      <Stack
        direction="row"
        useFlexGap
        spacing={1}
        sx={{ alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap' }}
      >
        <Typography variant="h4" component="h1" sx={{ overflowWrap: 'anywhere' }}>
          {title}
        </Typography>
        {actions && (
          <Stack
            direction="row"
            useFlexGap
            spacing={1}
            sx={{ flexWrap: 'wrap', maxWidth: '100%', '&:empty': { display: 'none' } }}
          >
            {actions}
          </Stack>
        )}
      </Stack>
      {description && (
        <Typography color="text.secondary" sx={{ maxWidth: '80ch' }}>
          {description}
        </Typography>
      )}
    </Stack>
  );
}
