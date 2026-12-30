import Queue, { StatusMessage } from 'typings/Queue';
import translate from 'Utilities/String/translate';
import { getDisplayStatusLabel, StatusKind } from './episodeDisplayStatus';

export interface QueueItemStatus {
  label: string;
  kind: StatusKind;
  isProblem: boolean;
  messages: StatusMessage[];
}

function getLabel({ displayStatus, size, sizeLeft }: Queue) {
  const label = getDisplayStatusLabel(displayStatus);

  return displayStatus === 'downloading' && size > 0
    ? `${label} ${Math.floor(((size - sizeLeft) / size) * 100)}%`
    : label;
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
    label: getLabel(item),
    kind,
    isProblem,
    messages,
  };
}

export default getQueueItemStatus;
