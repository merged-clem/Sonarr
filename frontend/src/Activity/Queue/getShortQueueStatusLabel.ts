import { EpisodeDisplayStatus } from 'Episode/Status/episodeDisplayStatus';
import { QueueStatusSource } from 'Episode/Status/getQueueItemStatus';
import { QueueStatusDetail } from 'typings/Queue';
import translate from 'Utilities/String/translate';

type PendingStatus = 'delay' | 'fallback' | 'downloadClientUnavailable';

// A word or two for each status, leaving out the percentage the chip is filled to
const SHORT_LABELS: Record<
  PendingStatus | QueueStatusDetail | EpisodeDisplayStatus,
  string
> = {
  delay: 'Delayed',
  fallback: 'ShortStatusFallback',
  downloadClientUnavailable: 'ShortStatusNoClient',
  fetchingMetadata: 'ShortStatusMetadata',
  dhtDisabled: 'ShortStatusNoDht',
  checking: 'ShortStatusChecking',
  moving: 'ShortStatusMoving',
  stalled: 'Stalled',
  missingFiles: 'ShortStatusNoFiles',
  clientError: 'ShortStatusError',
  pathError: 'ShortStatusBadPath',
  importBlocked: 'ShortStatusBlocked',
  notImported: 'ShortStatusSkipped',
  downloadFailed: 'ShortStatusFailed',
  downloadProblem: 'ShortStatusProblem',
  importing: 'Importing',
  waitingToImport: 'ShortStatusToImport',
  downloading: 'Downloading',
  downloaded: 'ShortStatusDone',
  queued: 'Queued',
  paused: 'Paused',
  pending: 'Pending',
  unknown: 'Unknown',
  missing: 'Missing',
  unmonitored: 'Unmonitored',
  episodeDownloaded: 'Downloaded',
};

// Picked in the same order as the full label in getQueueItemStatus
function getShortQueueStatusLabel({
  status,
  displayStatus,
  statusDetail,
}: QueueStatusSource) {
  if (displayStatus === 'pending' && status in SHORT_LABELS) {
    return translate(SHORT_LABELS[status as PendingStatus]);
  }

  const detail = displayStatus === 'downloadFailed' ? undefined : statusDetail;

  return translate(SHORT_LABELS[detail ?? displayStatus]);
}

export default getShortQueueStatusLabel;
