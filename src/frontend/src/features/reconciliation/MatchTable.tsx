import { Paper, Table, TableBody, TableCell, TableContainer, TableHead, TableRow } from '@mui/material';
import type { ReactNode } from 'react';

const columns = {
  exact: ['Reference', { amount: 'Amount' }, 'Invoice', 'Bank transaction', 'Reason'],
  ambiguous: ['Reference', { amount: 'Open amount' }, 'Reason', 'Invoices', 'Bank transactions'],
  classified: ['Record', 'Reference', { amount: 'Open amount' }, 'Reason'],
  smart: [
    'Rank', 'Score', 'Invoice', 'Bank transaction',
    { amount: 'Outstanding' }, { amount: 'Unapplied' }, { amount: 'Suggested' },
    'Flags', 'Signals',
  ],
};

interface MatchTableProps {
  kind: keyof typeof columns;
  actionColumn?: boolean;
  rows: ReactNode;
}

export function MatchTable({ kind, actionColumn, rows }: MatchTableProps) {
  return (
    <TableContainer component={Paper}>
      <Table size="small">
        <TableHead>
          <TableRow>
            {columns[kind].map((column) => typeof column === 'string'
              ? <TableCell key={column} scope="col">{column}</TableCell>
              : <TableCell key={column.amount} scope="col" align="right">{column.amount}</TableCell>)}
            {actionColumn ? <TableCell scope="col">Action</TableCell> : null}
          </TableRow>
        </TableHead>
        <TableBody>{rows}</TableBody>
      </Table>
    </TableContainer>
  );
}
