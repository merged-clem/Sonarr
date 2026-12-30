import { uniq } from 'lodash';
import { StatusMessage } from 'typings/Queue';
import getQueueStatus, { GetQueueStatusOptions } from './getQueueStatus';

interface GetQueueReasonOptions extends GetQueueStatusOptions {
  statusMessages?: StatusMessage[];
}

// Why an item needs attention, null when there is nothing wrong with it
function getQueueReason({
  statusMessages = [],
  ...item
}: GetQueueReasonOptions): string | null {
  const { status, trackedDownloadStatus = 'ok', errorMessage } = item;
  const reasons: string[] = [];

  // Some clients also set a message on completed downloads that are fine
  if (errorMessage && status !== 'completed') {
    reasons.push(errorMessage);
  }

  if (trackedDownloadStatus !== 'ok') {
    const messages = statusMessages.flatMap((m) => m.messages);

    // Messages without details only have a title, a generic summary when others have details
    reasons.push(
      ...(messages.length ? messages : statusMessages.map((m) => m.title))
    );
  }

  if (reasons.length) {
    return uniq(reasons).join(' · ');
  }

  return trackedDownloadStatus !== 'ok' ||
    ['failed', 'warning', 'downloadClientUnavailable'].includes(status)
    ? getQueueStatus(item).title
    : null;
}

export default getQueueReason;
