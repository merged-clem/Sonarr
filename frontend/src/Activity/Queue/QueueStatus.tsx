import React from 'react';
import ProgressLabel from 'Components/ProgressLabel';
import getQueueItemStatus, {
  getQueueSummary,
  QueueStatusSource,
} from 'Episode/Status/getQueueItemStatus';
import translate from 'Utilities/String/translate';
import styles from './QueueStatus.module.css';

// Status in words for places without room for all of the reasons
function QueueStatus({ item }: { item: QueueStatusSource }) {
  const { label, kind, isProblem, isSaidByLabel, messages, progress } =
    getQueueItemStatus(item);
  const summary =
    isProblem && !isSaidByLabel ? getQueueSummary(messages) : undefined;

  return (
    <>
      <ProgressLabel kind={kind} progress={progress}>
        {label}
      </ProgressLabel>

      {summary ? <div className={styles.reason}>{summary.text}</div> : null}

      {summary?.moreCount ? (
        <div className={styles.more}>
          {translate('ShowMoreCount', { count: summary.moreCount })}
        </div>
      ) : null}
    </>
  );
}

export default QueueStatus;
