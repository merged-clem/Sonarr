import React from 'react';
import ProgressLabel from 'Components/ProgressLabel';
import getQueueItemStatus, {
  getQueueSummary,
  QueueStatusSource,
} from 'Episode/Status/getQueueItemStatus';
import translate from 'Utilities/String/translate';
import getShortLabel from './getShortQueueStatusLabel';
import styles from './QueueStatus.module.css';

// Status in words for places without room for all of the reasons. The chip stays on
// one line, with a shorter label where the full one doesn't fit.
function QueueStatus({ item }: { item: QueueStatusSource }) {
  const { label, kind, isProblem, isSaidByLabel, messages, progress } =
    getQueueItemStatus(item);
  const summary =
    isProblem && !isSaidByLabel ? getQueueSummary(messages) : undefined;

  return (
    <>
      <ProgressLabel className={styles.chip} kind={kind} progress={progress}>
        <span className={styles.label}>{label}</span>
        <span className={styles.shortLabel} aria-hidden={true}>
          {getShortLabel(item)}
        </span>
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
