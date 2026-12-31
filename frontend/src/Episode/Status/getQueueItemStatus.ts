import Queue, { QueueStatusDetail, StatusMessage } from 'typings/Queue';
import translate from 'Utilities/String/translate';
import { getDisplayStatusLabel, StatusKind } from './episodeDisplayStatus';
import getDownloadStage, { DownloadStage } from './getDownloadStage';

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
      | 'statusDetail'
      | 'protocol'
    >
  >;

export interface QueueItemStatus {
  label: string;
  kind: StatusKind;
  isProblem: boolean;
  messages: StatusMessage[];
  // Percent downloaded, set when the label states it
  progress?: number;
  releaseTitle: string;
  // Where it is on the way into the library, unset when that isn't known
  stage?: DownloadStage;
  // The label and stage say all there is, the messages don't need to be shown until asked for
  isSaidByLabel: boolean;
}

// Words for what the client can tell apart within a status
const DETAIL_LABELS: Record<QueueStatusDetail, string> = {
  fetchingMetadata: 'FetchingMetadata',
  dhtDisabled: 'DhtDisabled',
  checking: 'CheckingFiles',
  moving: 'MovingFiles',
  stalled: 'Stalled',
  missingFiles: 'MissingFiles',
  clientError: 'DownloadError',
  pathError: 'PathProblem',
};

// The reasons Sonarr holds back a release before grabbing it
const PENDING_LABELS: Record<string, string> = {
  delay: 'Delayed',
  fallback: 'HeldAsFallback',
  downloadClientUnavailable: 'ClientUnavailable',
};

function getLabel(
  { status, displayStatus }: QueueStatusSource,
  statusDetail: QueueStatusDetail | undefined
) {
  if (displayStatus === 'pending' && PENDING_LABELS[status]) {
    return translate(PENDING_LABELS[status]);
  }

  if (statusDetail) {
    return translate(DETAIL_LABELS[statusDetail]);
  }

  return getDisplayStatusLabel(displayStatus);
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

  const { title, statusMessages, size, sizeLeft } = item;
  // Once it has failed, why the client held it up no longer matters
  const statusDetail =
    item.displayStatus === 'downloadFailed' ? undefined : item.statusDetail;
  const label = getLabel(item, statusDetail);
  const stage = getDownloadStage(item);
  const downloaded = getDownloadProgress(size, sizeLeft);
  const isDownloading = item.displayStatus === 'downloading' && !statusDetail;
  const isStopped = status === 'paused' || statusDetail === 'stalled';
  // A download that stopped only has a percentage worth stating once it got somewhere
  const progress =
    stage?.current === 'Download' &&
    (isDownloading || (isStopped && downloaded))
      ? downloaded
      : undefined;

  // Warnings from Sonarr and messages that have no label of their own have to be read
  const isSaidByLabel =
    !statusMessages?.length &&
    (!isProblem ||
      status === 'downloadClientUnavailable' ||
      (!!statusDetail && statusDetail !== 'pathError'));

  return {
    label: progress === undefined ? label : `${label} ${progress}%`,
    kind,
    isProblem,
    messages,
    progress,
    releaseTitle: title,
    stage,
    isSaidByLabel,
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
