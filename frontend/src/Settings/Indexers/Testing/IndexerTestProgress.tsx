import React, { useCallback } from 'react';
import Button from 'Components/Link/Button';
import ProgressBar from 'Components/ProgressBar';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import formatDuration from './formatDuration';
import {
  cancelIndexerTestRun,
  dismissIndexerTestRun,
  IndexerRunState,
  useIndexerTestRun,
} from './indexerTestStore';
import { useIndexerTestActions, useNow } from './useIndexerTests';
import styles from './IndexerTestProgress.module.css';

const COUNTS: { state: IndexerRunState; label: string }[] = [
  { state: 'passed', label: 'IndexerTestCountPassed' },
  { state: 'warning', label: 'IndexerTestCountWarnings' },
  { state: 'failed', label: 'IndexerTestCountFailed' },
  { state: 'error', label: 'IndexerTestCountErrors' },
  { state: 'testing', label: 'IndexerTestCountTesting' },
  { state: 'waiting', label: 'IndexerTestCountWaiting' },
  { state: 'cancelled', label: 'IndexerTestCountNotRun' },
];

interface IndexerTestProgressProps {
  onShowFailed?: () => void;
  onSelectFailed?: (ids: number[]) => void;
}

function IndexerTestProgress({
  onShowFailed,
  onSelectFailed,
}: IndexerTestProgressProps) {
  const run = useIndexerTestRun((state) => state.run);
  const { testIndexers } = useIndexerTestActions();
  const now = useNow(!!run && !run.finishedAt);

  const items = run?.items ?? [];
  const failed = items.filter(
    (item) => item.state === 'failed' || item.state === 'error'
  );

  const handleRetryPress = useCallback(() => {
    testIndexers(failed);
  }, [failed, testIndexers]);

  const handleSelectFailedPress = useCallback(() => {
    onSelectFailed?.(failed.map((item) => item.id));
  }, [failed, onSelectFailed]);

  if (!run) {
    return null;
  }

  const isRunning = !run.finishedAt;
  const done = items.filter(
    (item) =>
      item.state !== 'waiting' &&
      item.state !== 'testing' &&
      item.state !== 'cancelled'
  ).length;
  const testing = items.filter((item) => item.state === 'testing');

  let title = 'IndexerTestRunFinished';

  if (isRunning) {
    title = 'IndexerTestRunRunning';
  } else if (run.isCancelled) {
    title = 'IndexerTestRunCancelled';
  }

  return (
    <div className={styles.progress}>
      <div className={styles.header}>
        <div role="status">
          <strong>{translate(title)}</strong>
          {' · '}
          {translate('IndexerTestRunCount', { done, total: items.length })}
        </div>

        <div className={styles.elapsed}>
          {translate('IndexerTestRunElapsed', {
            elapsed: formatDuration((run.finishedAt ?? now) - run.startedAt),
          })}
        </div>
      </div>

      <ProgressBar
        ariaLabel={translate('IndexerTestRunCount', {
          done,
          total: items.length,
        })}
        progress={items.length ? (done / items.length) * 100 : 0}
      />

      <div className={styles.counts}>
        {COUNTS.map(({ state, label }) => {
          const count = items.filter((item) => item.state === state).length;

          return count ? (
            <span key={state} className={styles[state]}>
              {translate(label, { count })}
            </span>
          ) : null;
        })}
      </div>

      {testing.length ? (
        <div className={styles.detail}>
          {translate('IndexerTestRunTestingNow', {
            names: testing.map((item) => item.name).join(', '),
          })}
        </div>
      ) : null}

      {run.isCancelled ? (
        <div className={styles.detail}>
          {translate('IndexerTestRunCancelledHelp')}
        </div>
      ) : null}

      <div className={styles.buttons}>
        {isRunning ? (
          <Button onPress={cancelIndexerTestRun}>{translate('Cancel')}</Button>
        ) : (
          <>
            {failed.length ? (
              <Button kind={kinds.PRIMARY} onPress={handleRetryPress}>
                {translate('IndexerTestRetryFailed', { count: failed.length })}
              </Button>
            ) : null}

            {failed.length && onShowFailed ? (
              <Button onPress={onShowFailed}>
                {translate('IndexerTestShowFailing')}
              </Button>
            ) : null}

            {failed.length && onSelectFailed ? (
              <Button onPress={handleSelectFailedPress}>
                {translate('IndexerTestSelectFailed')}
              </Button>
            ) : null}

            <Button onPress={dismissIndexerTestRun}>
              {translate('Close')}
            </Button>
          </>
        )}
      </div>
    </div>
  );
}

export default IndexerTestProgress;
