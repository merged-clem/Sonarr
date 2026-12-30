import { useParams } from 'react-router';
import { Kind } from 'Helpers/Props/kinds';
import translate from 'Utilities/String/translate';
import { useQueueOption } from './queueOptionsStore';

export type QueueStatusGroupKey =
  | 'pending'
  | 'queued'
  | 'downloading'
  | 'paused'
  | 'waitingToImport'
  | 'importBlocked'
  | 'failed';

export interface QueueStatusGroup {
  key: QueueStatusGroupKey;
  title: () => string;
  to: string;
  kind?: Kind;
}

// Keys match QueueStatusGroup in the API, which decides what each group contains.
export const QUEUE_STATUS_GROUPS: QueueStatusGroup[] = [
  {
    key: 'pending',
    title: () => translate('Pending'),
    to: '/activity/queue/pending',
  },
  {
    key: 'queued',
    title: () => translate('Queued'),
    to: '/activity/queue/queued',
  },
  {
    key: 'downloading',
    title: () => translate('Downloading'),
    to: '/activity/queue/downloading',
  },
  {
    key: 'paused',
    title: () => translate('Paused'),
    to: '/activity/queue/paused',
  },
  {
    key: 'waitingToImport',
    title: () => translate('WaitingToImport'),
    to: '/activity/queue/waitingtoimport',
  },
  {
    key: 'importBlocked',
    title: () => translate('ImportBlocked'),
    to: '/activity/queue/importblocked',
    kind: 'warning',
  },
  {
    key: 'failed',
    title: () => translate('FailedOrWarning'),
    to: '/activity/queue/failed',
    kind: 'danger',
  },
];

// The status group of the current page, undefined on the full queue
export function useQueueStatusGroup() {
  const { statusGroup } = useParams();

  return QUEUE_STATUS_GROUPS.find(
    ({ key }) => key.toLowerCase() === statusGroup?.toLowerCase()
  );
}

// Status pages don't share the full queue's filter, a status filter there would leave them empty
export function useQueueFilterOption(isStatusPage: boolean) {
  const optionName = isStatusPage
    ? ('statusPageFilterKey' as const)
    : ('selectedFilterKey' as const);

  return { optionName, selectedFilterKey: useQueueOption(optionName) };
}
