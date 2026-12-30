import { Kind } from 'Helpers/Props/kinds';
import Queue, { StatusMessage } from 'typings/Queue';
import translate from 'Utilities/String/translate';

export interface QueueItemStatus {
  label: string;
  kind: Extract<Kind, 'danger' | 'warning' | 'purple' | 'default'>;
  isProblem: boolean;
  messages: StatusMessage[];
}

function getLabel(
  { status, trackedDownloadState, size, sizeLeft }: Queue,
  hasWarning: boolean,
  hasError: boolean
) {
  switch (status) {
    case 'completed':
      switch (trackedDownloadState) {
        case 'importBlocked':
          return translate('ImportBlocked');
        case 'failedPending':
        case 'failed':
          return translate('DownloadFailed');
        case 'importing':
          return translate('Importing');
        default:
          if (hasWarning || hasError) {
            return translate('NotImported');
          }

          return trackedDownloadState === 'importPending'
            ? translate('WaitingToImport')
            : translate('Downloaded');
      }

    case 'failed':
      return translate('DownloadFailed');
    case 'warning':
      return translate('DownloadProblem');
    case 'delay':
    case 'fallback':
    case 'downloadClientUnavailable':
      return translate('Pending');
    case 'paused':
      return translate('Paused');
    case 'queued':
      return translate('Queued');
    case 'downloading':
      return size > 0
        ? `${translate('Downloading')} ${Math.floor(
            ((size - sizeLeft) / size) * 100
          )}%`
        : translate('Downloading');
    default:
      return translate('Unknown');
  }
}

function getMessages({
  title,
  status,
  errorMessage,
  statusMessages = [],
}: Queue): StatusMessage[] {
  const messages: StatusMessage[] = [];

  if (status === 'downloadClientUnavailable') {
    messages.push({
      title: '',
      messages: [translate('PendingDownloadClientUnavailable')],
    });
  }

  if (errorMessage) {
    messages.push({ title: '', messages: [errorMessage] });
  }

  statusMessages.forEach((message) => {
    if (message.messages.length) {
      messages.push({
        // The release is already shown, only files inside of it need a name
        title: message.title === title ? '' : message.title,
        messages: message.messages,
      });
    } else {
      messages.push({ title: '', messages: [message.title] });
    }
  });

  return messages;
}

function getQueueItemStatus(item: Queue): QueueItemStatus {
  const { status, trackedDownloadState, trackedDownloadStatus } = item;

  const hasError =
    trackedDownloadStatus === 'error' ||
    trackedDownloadState === 'failed' ||
    trackedDownloadState === 'failedPending' ||
    trackedDownloadState === 'importBlocked' ||
    status === 'failed';

  const hasWarning =
    trackedDownloadStatus === 'warning' ||
    status === 'warning' ||
    status === 'downloadClientUnavailable';

  const isProblem = hasError || hasWarning;
  const messages = getMessages(item);

  if (isProblem && !messages.length) {
    messages.push({
      title: '',
      messages: [
        status === 'warning'
          ? translate('DownloadProblemNoReason')
          : translate('QueueNoReason'),
      ],
    });
  }

  const isNotImported = status === 'completed' && hasWarning;

  let kind: QueueItemStatus['kind'] = 'purple';

  if (hasError || isNotImported) {
    kind = 'danger';
  } else if (hasWarning) {
    kind = 'warning';
  } else if (status !== 'downloading' && status !== 'completed') {
    kind = 'default';
  }

  return {
    label: getLabel(item, hasWarning, hasError),
    kind,
    isProblem,
    messages,
  };
}

export default getQueueItemStatus;
