import React from 'react';
import {
  QUEUE_STATUS_GROUPS,
  QueueStatusGroup,
} from 'Activity/Queue/queueStatusGroups';
import PageSidebarStatus from 'Components/Page/Sidebar/PageSidebarStatus';
import translate from 'Utilities/String/translate';
import useQueueStatus from './useQueueStatus';

function createStatusComponent({ key, kind }: QueueStatusGroup) {
  return function QueueStatusGroupCount() {
    const { count } = useQueueStatus(key);

    return (
      <PageSidebarStatus
        aria-label={
          count === 1
            ? translate('QueueItem')
            : translate('QueueItems', { count })
        }
        count={count}
        errors={kind === 'danger'}
        warnings={kind === 'warning'}
      />
    );
  };
}

const queueStatusSidebarItems = QUEUE_STATUS_GROUPS.map((group) => ({
  title: group.title,
  to: group.to,
  statusComponent: createStatusComponent(group),
}));

export default queueStatusSidebarItems;
