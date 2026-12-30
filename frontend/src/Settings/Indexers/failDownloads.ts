import type { IndexerModel } from './useIndexers';

export const FAIL_DOWNLOADS = [
  { value: 0, label: 'FailDownloadsExecutables' },
  { value: 1, label: 'FailDownloadsPotentiallyDangerous' },
  { value: 2, label: 'FailDownloadsUserDefined' },
];

// Undefined when the indexer type has no such setting
export function getFailDownloads(indexer: IndexerModel) {
  const field = indexer.fields.find((f) => f.name === 'failDownloads');

  if (!field) {
    return undefined;
  }

  return (field.value as number[] | null) ?? [];
}
