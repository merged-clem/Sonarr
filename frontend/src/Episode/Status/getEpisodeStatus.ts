import getDownloadMatchReason, {
  DownloadCheck,
} from 'DownloadMatch/getDownloadMatchReason';
import { EpisodeDownloadMatch } from 'DownloadMatch/useDownloadMatch';
import Episode from 'Episode/Episode';
import Queue, { StatusMessage } from 'typings/Queue';
import isBefore from 'Utilities/Date/isBefore';
import translate from 'Utilities/String/translate';
import {
  EpisodeDisplayStatus,
  getDisplayStatusKind,
  getDisplayStatusLabel,
  StatusKind,
} from './episodeDisplayStatus';
import getQueueItemStatus, { QueueItemStatus } from './getQueueItemStatus';
import type {
  EpisodeLastHistory,
  UnimportedFile,
} from './ImportStatusProvider';

export interface StatusReason {
  key: string;
  label: string;
  // Release or file the reason is about
  subject?: string;
  date?: string;
  messages: StatusMessage[];
  // Something went wrong, as opposed to information about a missing episode
  isProblem: boolean;
  // Set when the reason applies to a release with several episodes
  episodeCount?: number;
  // It's known where the download is or what state it's in
  isDownloadKnown?: boolean;
  // A file for the episode is waiting to be imported
  isImportable?: boolean;
  // Set when files for this episode can be reviewed
  importEpisodeId?: number;
  // Set when the downloads folder can be checked directly from this reason
  canCheckDownloads?: boolean;
  // Set for a download in the queue, shown with its status pill
  queueStatus?: QueueItemStatus;
  // The status pill of the episode already says this and has the details
  isInStatus?: boolean;
  // The download the status pill is for, its details have the messages
  isStatusDownload?: boolean;
}

export interface EpisodeStatusInfo {
  label: string;
  kind: StatusKind;
  // Not set for episodes that haven't aired
  displayStatus?: EpisodeDisplayStatus;
  // Percent downloaded, set when the label states it
  progress?: number;
  // Set when the status is that of a download in the queue
  queueStatus?: QueueItemStatus;
  isMissing: boolean;
  reasons: StatusReason[];
}

interface EpisodeStatusSources {
  queueItems: Queue[];
  files: UnimportedFile[];
  history?: EpisodeLastHistory;
  isHistoryKnown: boolean;
  downloadMatch?: EpisodeDownloadMatch;
  downloadCheck?: DownloadCheck;
}

const toMessages = (...messages: string[]): StatusMessage[] => [
  { title: '', messages },
];

export function getQueueReason(item: Queue): StatusReason | undefined {
  const queueStatus = getQueueItemStatus(item);
  const { label, isProblem, messages } = queueStatus;

  if (!messages.length) {
    return undefined;
  }

  return {
    key: `queue-${item.id}`,
    label,
    subject: item.title,
    messages,
    isProblem,
    episodeCount: item.episodeIds.length,
    queueStatus,
  };
}

export function getFileReason({
  relativePath,
  checked,
  reasons,
}: UnimportedFile): StatusReason {
  let messages = reasons;

  if (!checked) {
    messages = [translate('UnimportedFileNotChecked')];
  } else if (!reasons.length) {
    messages = [translate('UnimportedFileNoReason')];
  }

  return {
    key: `file-${relativePath}`,
    label: translate('FileNotImported'),
    subject: relativePath,
    messages: toMessages(...messages),
    isProblem: true,
  };
}

function getHistoryReason({
  episodeId,
  eventType,
  date,
  sourceTitle,
  downloadClient,
  message,
  reason,
}: EpisodeLastHistory): StatusReason | undefined {
  const base = { key: `history-${episodeId}`, subject: sourceTitle, date };

  switch (eventType) {
    case 'downloadFailed':
      return {
        ...base,
        label: translate('DownloadFailed'),
        messages: toMessages(message ?? translate('HistoryNoReason')),
        isProblem: true,
      };

    case 'grabbed':
      return {
        ...base,
        label: translate('GrabbedNotImported'),
        messages: toMessages(
          downloadClient
            ? translate('GrabbedNotImportedClientReason', { downloadClient })
            : translate('GrabbedNotImportedReason')
        ),
        isProblem: true,
      };

    case 'downloadIgnored':
      return {
        ...base,
        label: translate('DownloadIgnored'),
        messages: toMessages(message ?? translate('HistoryNoReason')),
        isProblem: false,
      };

    case 'episodeFileDeleted': {
      const reasons: Record<string, string> = {
        Manual: translate('DeletedReasonManual'),
        MissingFromDisk: translate('DeletedReasonEpisodeMissingFromDisk'),
        Upgrade: translate('DeletedReasonUpgrade'),
      };

      return {
        ...base,
        label: translate('EpisodeFileDeleted'),
        messages: toMessages(
          reasons[reason ?? ''] ?? translate('HistoryNoReason')
        ),
        isProblem: false,
      };
    }

    case 'downloadFolderImported':
    case 'seriesFolderImported':
      return {
        ...base,
        label: translate('ImportedFileGone'),
        messages: toMessages(translate('ImportedFileGoneReason')),
        isProblem: false,
      };

    default:
      return undefined;
  }
}

function getSearchReason(episode: Episode, hasHistory: boolean): StatusReason {
  const messages = [];

  if (!hasHistory) {
    messages.push(translate('NoDownloadRecorded'));
  }

  if (!episode.lastSearchTime) {
    messages.push(translate('NoSearchRecorded'));
  }

  return {
    key: `search-${episode.id}`,
    label: episode.lastSearchTime ? translate('LastSearched') : '',
    date: episode.lastSearchTime,
    messages: messages.length ? toMessages(messages.join(' ')) : [],
    isProblem: false,
  };
}

function getMissingLabel(
  { airDateUtc, monitored }: Episode,
  fileReasons: StatusReason[],
  historyStatus: EpisodeDisplayStatus | undefined
): Omit<EpisodeStatusInfo, 'reasons'> {
  const isMissing = !!monitored && !!airDateUtc && isBefore(airDateUtc);

  const fromDisplayStatus = (displayStatus: EpisodeDisplayStatus) => ({
    label: getDisplayStatusLabel(displayStatus),
    kind: getDisplayStatusKind(displayStatus),
    displayStatus,
    isMissing,
  });

  if (fileReasons.length) {
    return fromDisplayStatus('notImported');
  }

  if (historyStatus) {
    return fromDisplayStatus(historyStatus);
  }

  if (!airDateUtc) {
    return { label: translate('Tba'), kind: 'default', isMissing };
  }

  if (!monitored) {
    return fromDisplayStatus('unmonitored');
  }

  return isMissing
    ? fromDisplayStatus('missing')
    : { label: translate('Unaired'), kind: 'default', isMissing };
}

/**
 * Only reports what is recorded in the queue, in history or by the last disk scan. When there is nothing recorded
 * that is what's shown, a reason must never be assumed.
 */
function getStatusFromSources(
  episode: Episode,
  {
    queueItems,
    files,
    history,
    isHistoryKnown,
    downloadMatch,
    downloadCheck,
  }: EpisodeStatusSources
): EpisodeStatusInfo {
  const fileReasons = files.map(getFileReason);
  const downloadReason = getDownloadMatchReason(
    episode.id,
    downloadMatch,
    downloadCheck,
    isHistoryKnown && history?.eventType === 'grabbed'
  );

  if (queueItems.length) {
    const item =
      queueItems.find((i) => getQueueItemStatus(i).isProblem) ?? queueItems[0];
    const queueStatus = getQueueItemStatus(item);
    const { label, kind, progress, isSaidByLabel } = queueStatus;

    return {
      label,
      kind,
      progress,
      queueStatus,
      displayStatus: item.displayStatus,
      isMissing: false,
      reasons: [
        ...queueItems.flatMap((queueItem) => {
          const reason = getQueueReason(queueItem);

          if (!reason) {
            return [];
          }

          return queueItem === item
            ? [{ ...reason, isStatusDownload: true, isInStatus: isSaidByLabel }]
            : [reason];
        }),
        ...fileReasons,
        // The queue already says whether it's still downloading
        ...(downloadReason?.importEpisodeId ? [downloadReason] : []),
      ],
    };
  }

  if (episode.episodeFileId) {
    return {
      label: translate('Downloaded'),
      kind: 'default',
      displayStatus: 'episodeDownloaded',
      isMissing: false,
      reasons: fileReasons,
    };
  }

  if (episode.grabbed) {
    return {
      label: translate('Downloading'),
      kind: 'purple',
      displayStatus: 'downloading',
      isMissing: false,
      reasons: fileReasons,
    };
  }

  const historyReason =
    isHistoryKnown && history ? getHistoryReason(history) : undefined;

  // Its message says it's unknown what happened to the release, which isn't true once it was found
  if (
    historyReason &&
    history?.eventType === 'grabbed' &&
    downloadReason?.isDownloadKnown
  ) {
    historyReason.messages = [];
  }

  const status = getMissingLabel(
    episode,
    fileReasons,
    isHistoryKnown ? history?.displayStatus : undefined
  );
  const reasons = [...fileReasons];

  // Something that can be done about it comes before what went wrong
  if (downloadReason?.importEpisodeId) {
    reasons.unshift(downloadReason);
  }

  if (historyReason) {
    reasons.push(historyReason);
  }

  if (
    isHistoryKnown &&
    status.isMissing &&
    !reasons.some((reason) => reason.isProblem)
  ) {
    reasons.push(getSearchReason(episode, !!history));
  }

  if (downloadReason && !downloadReason.importEpisodeId) {
    reasons.push(downloadReason);
  }

  return { ...status, reasons };
}

// The Missing and Cutoff Unmet lists are sorted by the status the server returned, so that's what they show. It only
// differs from what is known here for as long as one of the two is being refreshed.
function getEpisodeStatus(
  episode: Episode,
  sources: EpisodeStatusSources
): EpisodeStatusInfo {
  const status = getStatusFromSources(episode, sources);
  const { displayStatus } = episode;

  if (!displayStatus || displayStatus === status.displayStatus) {
    return status;
  }

  return {
    ...status,
    label: getDisplayStatusLabel(displayStatus),
    kind: getDisplayStatusKind(displayStatus),
    displayStatus,
    progress: undefined,
    queueStatus: undefined,
    reasons: status.reasons.map((reason) => ({
      ...reason,
      isInStatus: false,
    })),
  };
}

export default getEpisodeStatus;
