import Episode from 'Episode/Episode';
import { Kind } from 'Helpers/Props/kinds';
import Queue, { StatusMessage } from 'typings/Queue';
import isBefore from 'Utilities/Date/isBefore';
import translate from 'Utilities/String/translate';
import getQueueItemStatus from './getQueueItemStatus';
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
}

export interface EpisodeStatusInfo {
  label: string;
  kind: Extract<Kind, 'danger' | 'warning' | 'purple' | 'default'>;
  isMissing: boolean;
  isInQueue: boolean;
  reasons: StatusReason[];
}

interface EpisodeStatusSources {
  queueItems: Queue[];
  files: UnimportedFile[];
  history?: EpisodeLastHistory;
  isHistoryKnown: boolean;
}

const toMessages = (...messages: string[]): StatusMessage[] => [
  { title: '', messages },
];

export function getQueueReason(item: Queue): StatusReason | undefined {
  const { label, isProblem, messages } = getQueueItemStatus(item);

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
  historyReason: StatusReason | undefined,
  eventType: EpisodeLastHistory['eventType'] | undefined
): Pick<EpisodeStatusInfo, 'label' | 'kind' | 'isMissing'> {
  const isMissing = !!monitored && !!airDateUtc && isBefore(airDateUtc);

  if (fileReasons.length) {
    return { label: translate('NotImported'), kind: 'danger', isMissing };
  }

  if (historyReason?.isProblem) {
    return {
      label:
        eventType === 'grabbed'
          ? translate('NotImported')
          : translate('DownloadFailed'),
      kind: 'danger',
      isMissing,
    };
  }

  if (!airDateUtc) {
    return { label: translate('Tba'), kind: 'default', isMissing };
  }

  if (!monitored) {
    return { label: translate('Unmonitored'), kind: 'default', isMissing };
  }

  return isMissing
    ? { label: translate('Missing'), kind: 'warning', isMissing }
    : { label: translate('Unaired'), kind: 'default', isMissing };
}

/**
 * Only reports what is recorded in the queue, in history or by the last disk scan. When there is nothing recorded
 * that is what's shown, a reason must never be assumed.
 */
function getEpisodeStatus(
  episode: Episode,
  { queueItems, files, history, isHistoryKnown }: EpisodeStatusSources
): EpisodeStatusInfo {
  const fileReasons = files.map(getFileReason);

  if (queueItems.length) {
    const statuses = queueItems.map(getQueueItemStatus);
    const { label, kind } = statuses.find((s) => s.isProblem) ?? statuses[0];

    return {
      label,
      kind,
      isMissing: false,
      isInQueue: true,
      reasons: [
        ...queueItems
          .map(getQueueReason)
          .filter((reason): reason is StatusReason => !!reason),
        ...fileReasons,
      ],
    };
  }

  if (episode.episodeFileId) {
    return {
      label: translate('Downloaded'),
      kind: 'default',
      isMissing: false,
      isInQueue: false,
      reasons: fileReasons,
    };
  }

  if (episode.grabbed) {
    return {
      label: translate('Downloading'),
      kind: 'purple',
      isMissing: false,
      isInQueue: false,
      reasons: fileReasons,
    };
  }

  const historyReason =
    isHistoryKnown && history ? getHistoryReason(history) : undefined;
  const status = getMissingLabel(
    episode,
    fileReasons,
    historyReason,
    history?.eventType
  );
  const reasons = [...fileReasons];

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

  return { ...status, isInQueue: false, reasons };
}

export default getEpisodeStatus;
