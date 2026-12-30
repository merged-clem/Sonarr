import { Kind } from 'Helpers/Props/kinds';
import translate from 'Utilities/String/translate';

// Decided by the server, which sorts and filters by it. Has the same names as EpisodeDisplayStatus.cs.
export type EpisodeDisplayStatus =
  | 'importBlocked'
  | 'notImported'
  | 'downloadFailed'
  | 'downloadProblem'
  | 'importing'
  | 'waitingToImport'
  | 'downloading'
  | 'downloaded'
  | 'queued'
  | 'paused'
  | 'pending'
  | 'unknown'
  | 'missing'
  | 'unmonitored'
  | 'episodeDownloaded';

export type StatusKind = Extract<
  Kind,
  'danger' | 'warning' | 'purple' | 'default'
>;

const KINDS: Partial<Record<EpisodeDisplayStatus, StatusKind>> = {
  importBlocked: 'danger',
  notImported: 'danger',
  downloadFailed: 'danger',
  downloadProblem: 'warning',
  importing: 'purple',
  waitingToImport: 'purple',
  downloading: 'purple',
  downloaded: 'purple',
  missing: 'warning',
};

// Statuses an episode without a file can have when it isn't in the queue
const NOT_QUEUED_STATUSES: EpisodeDisplayStatus[] = [
  'notImported',
  'downloadFailed',
  'missing',
];

export const CUTOFF_UNMET_STATUSES: EpisodeDisplayStatus[] = [
  'importBlocked',
  'notImported',
  'downloadFailed',
  'downloadProblem',
  'importing',
  'waitingToImport',
  'downloading',
  'downloaded',
  'queued',
  'paused',
  'pending',
  'unknown',
];

export const MISSING_STATUSES: EpisodeDisplayStatus[] = [
  ...CUTOFF_UNMET_STATUSES,
  'missing',
];

export function getDisplayStatusLabel(status: EpisodeDisplayStatus) {
  return translate(status.charAt(0).toUpperCase() + status.slice(1));
}

export function getDisplayStatusKind(status: EpisodeDisplayStatus) {
  return KINDS[status] ?? 'default';
}

export function isOnlyInQueue(
  statuses: EpisodeDisplayStatus[] = [],
  hasFiles: boolean
) {
  return (
    statuses.length > 0 &&
    (hasFiles || !statuses.some((s) => NOT_QUEUED_STATUSES.includes(s)))
  );
}
