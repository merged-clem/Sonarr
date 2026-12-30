import Queue, { StatusMessage } from 'typings/Queue';
import translate from 'Utilities/String/translate';
import { getDisplayStatusLabel, StatusKind } from './episodeDisplayStatus';

// The API leaves out what a download doesn't have
export type QueueStatusSource = Pick<
  Queue,
  'title' | 'status' | 'displayStatus' | 'size' | 'sizeLeft'
> &
  Partial<
    Pick<
      Queue,
      | 'trackedDownloadState'
      | 'trackedDownloadStatus'
      | 'statusMessages'
      | 'errorMessage'
    >
  >;

export interface QueueItemStatus {
  label: string;
  kind: StatusKind;
  isProblem: boolean;
  messages: StatusMessage[];
  // Percent downloaded, set when the label states it
  progress?: number;
}

// Undefined while the size of the download isn't known
export function getDownloadProgress(size: number, sizeLeft: number) {
  return size > 0
    ? Math.min(100, Math.max(0, Math.floor(((size - sizeLeft) / size) * 100)))
    : undefined;
}

function getMessages(
  { title, status, errorMessage, statusMessages = [] }: QueueStatusSource,
  isProblem: boolean
): StatusMessage[] {
  const messages: StatusMessage[] = [];

  if (status === 'downloadClientUnavailable') {
    messages.push({
      title: '',
      messages: [translate('PendingDownloadClientUnavailable')],
    });
  }

  // Some clients also set a message on completed downloads that are fine, so it
  // only explains a completed download when nothing else does
  if (
    errorMessage &&
    (status !== 'completed' || (isProblem && !statusMessages.length))
  ) {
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

function getQueueItemStatus(item: QueueStatusSource): QueueItemStatus {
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
  const messages = getMessages(item, isProblem);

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

  const { displayStatus, size, sizeLeft } = item;
  const label = getDisplayStatusLabel(displayStatus);
  const progress =
    displayStatus === 'downloading'
      ? getDownloadProgress(size, sizeLeft)
      : undefined;

  return {
    label: progress === undefined ? label : `${label} ${progress}%`,
    kind,
    isProblem,
    messages,
    progress,
  };
}

// Downloads that are only progressing can be shown as a progress bar
export function hasQueueProgress({
  status,
  trackedDownloadStatus = 'ok',
}: Pick<QueueStatusSource, 'status' | 'trackedDownloadStatus'>) {
  return (
    (status === 'downloading' || status === 'paused') &&
    trackedDownloadStatus === 'ok'
  );
}

// The one line to show where there is no room for all of the messages
export function getQueueSummary(messages: StatusMessage[]) {
  // A message about the download as a whole says more than one about a file in it
  const first = messages.find(({ title }) => !title) ?? messages[0];

  if (!first) {
    return undefined;
  }

  const [line] = first.messages;
  const count = messages.reduce((total, m) => total + m.messages.length, 0);

  return {
    text: first.title ? `${first.title}: ${line}` : line,
    moreCount: count - 1,
  };
}

export default getQueueItemStatus;
