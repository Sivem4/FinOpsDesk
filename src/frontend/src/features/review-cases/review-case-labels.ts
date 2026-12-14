import type { ReviewCaseOutcomeName, ReviewCaseReasonName, ReviewCaseSourceName } from './review-case-api';

export const reasonLabels = {
  CompetingMatch: 'Competing match',
  NeedsInvestigation: 'Needs investigation',
} satisfies Record<ReviewCaseReasonName, string>;

export const outcomeLabels = {
  AllocationRecorded: 'Allocation recorded',
  NoActionRequired: 'No action required',
  HandledOutside: 'Handled externally',
} satisfies Record<ReviewCaseOutcomeName, string>;

export const sourceLabels = {
  manual: 'Manual',
  'exact-1': 'Exact matching',
  'smart-1': 'Smart suggestions',
} satisfies Record<ReviewCaseSourceName, string>;

export function recordedSource(source: ReviewCaseSourceName | null): string {
  if (source === null) {
    return 'None';
  }

  return source === 'manual' ? sourceLabels.manual : `${sourceLabels[source]} (${source})`;
}

export function outcomeLabel(outcome: ReviewCaseOutcomeName | null): string {
  return outcome === null ? 'none' : outcomeLabels[outcome];
}
