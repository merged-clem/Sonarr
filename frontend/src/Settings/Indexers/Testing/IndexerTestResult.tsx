import React from 'react';
import Label from 'Components/Label';
import { kinds } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import formatDuration from './formatDuration';
import {
  IndexerRunState,
  IndexerTestFailureKind,
  IndexerTestOutcome,
  useIndexerTestRun,
} from './indexerTestStore';
import useFormatWhen from './useFormatWhen';
import { useNow } from './useIndexerTests';
import styles from './IndexerTestResult.module.css';

const HINTS: Record<IndexerTestFailureKind, string | null> = {
  unknown: null,
  timeout: 'IndexerTestHintTimeout',
  cloudflareCheck: 'IndexerTestHintCloudflareCheck',
  cloudflare: 'IndexerTestHintCloudflare',
  cloudflareOrigin: 'IndexerTestHintCloudflareOrigin',
  unauthorized: 'IndexerTestHintUnauthorized',
  forbidden: 'IndexerTestHintForbidden',
  notFound: 'IndexerTestHintNotFound',
  rateLimited: 'IndexerTestHintRateLimited',
  serverError: 'IndexerTestHintServerError',
  redirect: 'IndexerTestHintRedirect',
  webPage: 'IndexerTestHintWebPage',
  login: 'IndexerTestHintLogin',
  unreachable: 'IndexerTestHintUnreachable',
  apiKey: 'IndexerTestHintApiKey',
  noResults: 'IndexerTestHintNoResults',
};

const STATES = {
  waiting: { label: 'IndexerTestWaiting', kind: kinds.DISABLED },
  testing: { label: 'IndexerTestTesting', kind: kinds.PRIMARY },
  cancelled: { label: 'IndexerTestNotRun', kind: kinds.DISABLED },
  passed: { label: 'IndexerTestPassedStatus', kind: kinds.SUCCESS },
  warning: { label: 'IndexerTestWarningStatus', kind: kinds.WARNING },
  failed: { label: 'IndexerTestFailedStatus', kind: kinds.DANGER },
  error: { label: 'IndexerTestErrorStatus', kind: kinds.WARNING },
} as const;

interface IndexerTestResultProps {
  indexerId: number;
  result?: IndexerTestOutcome;
  // Leaves out the raw error text, which is then only in the tooltip
  isCompact?: boolean;
}

function IndexerTestResult({
  indexerId,
  result,
  isCompact = false,
}: IndexerTestResultProps) {
  const formatWhen = useFormatWhen();
  const startedAt = useIndexerTestRun(({ testing }) => testing[indexerId]);
  const runState = useIndexerTestRun(
    ({ run }) => run?.items.find((item) => item.id === indexerId)?.state
  );
  const now = useNow(!!startedAt);

  let state: IndexerRunState | undefined = result?.state;

  if (startedAt) {
    state = 'testing';
  } else if (runState === 'waiting') {
    state = 'waiting';
  } else if (!state) {
    state = runState;
  }

  if (!state) {
    return (
      <span className={styles.muted}>{translate('ProviderNotTested')}</span>
    );
  }

  const isPending = state === 'testing' || state === 'waiting';

  return (
    <div className={isCompact ? styles.compactResult : styles.result}>
      <div className={styles.summary}>
        <Label kind={STATES[state].kind} outline={state === 'waiting'}>
          {translate(STATES[state].label)}
        </Label>

        <span className={styles.muted}>
          {startedAt ? formatDuration(now - startedAt) : null}
          {!isPending && result ? formatWhen(result.testedAt) : null}
        </span>
      </div>

      {isPending
        ? null
        : result?.failures.map((failure, index) => {
            const hint = HINTS[failure.kind];

            return (
              <div
                key={index}
                className={styles.failure}
                title={isCompact ? failure.message : undefined}
              >
                {hint ? (
                  <div className={styles.hint}>{translate(hint)}</div>
                ) : null}
                {isCompact && hint ? null : (
                  <div className={styles.message}>{failure.message}</div>
                )}
              </div>
            );
          })}
    </div>
  );
}

export default IndexerTestResult;
