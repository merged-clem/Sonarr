import { SortDirection } from 'Helpers/Props/sortDirections';
import { IndexerTestOutcome } from '../Testing/indexerTestStore';
import { IndexerStatus } from '../Testing/useIndexerTests';
import { IndexerModel } from '../useIndexers';

export interface IndexerRowData {
  indexer: IndexerModel;
  result?: IndexerTestOutcome;
  status?: IndexerStatus;
  failDownloads?: number[];
  isFailing: boolean;
}

// Ascending puts what needs attention first
const RESULT_RANK = {
  failed: 0,
  error: 1,
  warning: 2,
  notTested: 3,
  passed: 4,
};

function getSortValue(
  { indexer, result, status, failDownloads }: IndexerRowData,
  sortKey: string
): number | string {
  switch (sortKey) {
    case 'usedFor':
      return [
        indexer.enableRss,
        indexer.enableAutomaticSearch,
        indexer.enableInteractiveSearch,
      ].filter(Boolean).length;
    case 'priority':
      return indexer.priority;
    case 'lastTest':
      return RESULT_RANK[result?.state ?? 'notTested'];

    case 'sonarrStatus': {
      if (status?.disabledTill) {
        return -Number.MAX_SAFE_INTEGER;
      }

      return status?.mostRecentFailure
        ? -Date.parse(status.mostRecentFailure)
        : 0;
    }

    case 'failDownloads':
      return failDownloads ? failDownloads.length : Number.MAX_SAFE_INTEGER;
    default:
      return indexer.name.toLowerCase();
  }
}

export default function sortIndexerRows(
  rows: IndexerRowData[],
  sortKey: string,
  sortDirection: SortDirection
) {
  const direction = sortDirection === 'descending' ? -1 : 1;

  return [...rows].sort((a, b) => {
    const first = getSortValue(a, sortKey);
    const second = getSortValue(b, sortKey);

    if (first !== second) {
      return (first < second ? -1 : 1) * direction;
    }

    return a.indexer.name.localeCompare(b.indexer.name);
  });
}
