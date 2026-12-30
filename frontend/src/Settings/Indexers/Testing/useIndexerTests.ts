import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useEffect, useState } from 'react';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import {
  IndexerTestOutcome,
  startIndexerTestRun,
  testIndexerById,
  useIndexerTestResults,
  useIndexerTestRun,
} from './indexerTestStore';

const STATUS_PATH = '/indexer/status';

// What Sonarr itself has recorded from searches, RSS syncs and tests
export interface IndexerStatus {
  indexerId: number;
  initialFailure?: string;
  mostRecentFailure?: string;
  disabledTill?: string;
}

export const useIndexerStatus = () => {
  const { data } = useApiQuery<IndexerStatus[]>({
    path: STATUS_PATH,
    queryOptions: {
      refetchInterval: 60000,
    },
  });

  return new Map(data?.map((status) => [status.indexerId, status]));
};

export const useIndexerTestActions = () => {
  const queryClient = useQueryClient();

  const refreshStatus = useCallback(() => {
    queryClient.invalidateQueries({ queryKey: [STATUS_PATH] });
  }, [queryClient]);

  const testIndexers = useCallback(
    (indexers: { id: number; name: string }[]) =>
      startIndexerTestRun(indexers, refreshStatus),
    [refreshStatus]
  );

  const testIndexer = useCallback(
    (indexer: { id: number; name: string }) =>
      testIndexerById(indexer, refreshStatus),
    [refreshStatus]
  );

  return { testIndexers, testIndexer };
};

export const useIsIndexerTestRunning = () =>
  useIndexerTestRun(({ run }) => !!run && !run.finishedAt);

// Results are dropped when an ID now belongs to a differently named indexer
export const getLastResult = (
  results: Record<number, IndexerTestOutcome>,
  { id, name }: { id: number; name: string }
) => {
  const result = results[id];

  return result?.name === name ? result : undefined;
};

export const useLastIndexerTestResults = () =>
  useIndexerTestResults(({ results }) => results);

// Re-renders every second so that running timers move
export const useNow = (isTicking: boolean) => {
  const [now, setNow] = useState(Date.now);

  useEffect(() => {
    if (!isTicking) {
      return;
    }

    setNow(Date.now());

    const interval = setInterval(() => setNow(Date.now()), 1000);

    return () => clearInterval(interval);
  }, [isTicking]);

  return now;
};
