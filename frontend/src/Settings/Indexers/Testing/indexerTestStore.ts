import { create } from 'zustand';
import { createPersist } from 'Helpers/createPersist';
import fetchJson, { ApiError } from 'Utilities/Fetch/fetchJson';
import getQueryPath from 'Utilities/Fetch/getQueryPath';

// Browsers allow six requests per host, this leaves some for the rest of the UI
const CONCURRENCY = 4;

export type IndexerTestFailureKind =
  | 'unknown'
  | 'timeout'
  | 'cloudflareCheck'
  | 'cloudflare'
  | 'cloudflareOrigin'
  | 'unauthorized'
  | 'forbidden'
  | 'notFound'
  | 'rateLimited'
  | 'serverError'
  | 'redirect'
  | 'webPage'
  | 'login'
  | 'unreachable'
  | 'apiKey'
  | 'noResults';

export interface IndexerTestFailure {
  message: string;
  isWarning: boolean;
  kind: IndexerTestFailureKind;
}

// 'error' means Sonarr never answered, which says nothing about the indexer
export type IndexerTestOutcomeState = 'passed' | 'warning' | 'failed' | 'error';

export interface IndexerTestOutcome {
  name: string;
  state: IndexerTestOutcomeState;
  testedAt: string;
  failures: IndexerTestFailure[];
}

export type IndexerRunState =
  | 'waiting'
  | 'testing'
  | 'cancelled'
  | IndexerTestOutcomeState;

export interface IndexerRunItem {
  id: number;
  name: string;
  state: IndexerRunState;
}

export interface IndexerTestRun {
  items: IndexerRunItem[];
  startedAt: number;
  finishedAt?: number;
  isCancelled: boolean;
}

interface IndexerTarget {
  id: number;
  name: string;
}

interface IndexerTestResponse {
  id: number;
  isValid: boolean;
  failures: IndexerTestFailure[];
}

// Sonarr does not keep test results, so the last one is remembered by this browser
export const useIndexerTestResults = createPersist<{
  results: Record<number, IndexerTestOutcome>;
}>('indexer_test_results', () => ({ results: {} }));

export const useIndexerTestRun = create<{
  run?: IndexerTestRun;
  // Start time of each test that is in progress
  testing: Record<number, number>;
}>()(() => ({ testing: {} }));

let controller: AbortController | undefined = undefined;

function setRunItem(id: number, state: IndexerRunState) {
  useIndexerTestRun.setState(({ run }) => ({
    run: run && {
      ...run,
      items: run.items.map((item) =>
        item.id === id ? { ...item, state } : item
      ),
    },
  }));
}

function setTesting(id: number, startedAt: number | undefined) {
  useIndexerTestRun.setState(({ testing }) => {
    const next = { ...testing };

    if (startedAt === undefined) {
      delete next[id];
    } else {
      next[id] = startedAt;
    }

    return { testing: next };
  });
}

export async function testIndexerById(
  { id, name }: IndexerTarget,
  onSettled: () => void,
  signal?: AbortSignal
): Promise<IndexerTestOutcomeState | undefined> {
  setTesting(id, Date.now());

  const outcome = await requestTest(id, signal);

  setTesting(id, undefined);

  if (!outcome) {
    return undefined;
  }

  useIndexerTestResults.setState(({ results }) => ({
    results: {
      ...results,
      [id]: { name, ...outcome, testedAt: new Date().toISOString() },
    },
  }));

  onSettled();

  return outcome.state;
}

// Undefined when the test was cancelled
async function requestTest(
  id: number,
  signal?: AbortSignal
): Promise<
  { state: IndexerTestOutcomeState; failures: IndexerTestFailure[] } | undefined
> {
  try {
    const result = await fetchJson<IndexerTestResponse, void>({
      path: getQueryPath(`/indexer/${id}/test`),
      method: 'POST',
      headers: {
        'X-Api-Key': window.Sonarr.apiKey,
        'X-Sonarr-Client': 'Sonarr',
      },
      signal,
    });

    const passedState = result.failures.length ? 'warning' : 'passed';

    return {
      state: result.isValid ? passedState : 'failed',
      failures: result.failures,
    };
  } catch (error) {
    if (signal?.aborted) {
      return undefined;
    }

    return {
      state: 'error',
      failures: [
        {
          message:
            (error instanceof ApiError && error.statusBody?.message) ||
            (error as Error).message,
          isWarning: false,
          kind: 'unknown',
        },
      ],
    };
  }
}

export async function startIndexerTestRun(
  indexers: IndexerTarget[],
  onSettled: () => void
) {
  const current = useIndexerTestRun.getState().run;

  if ((current && !current.finishedAt) || !indexers.length) {
    return;
  }

  controller = new AbortController();

  const { signal } = controller;
  const queue = indexers.map(({ id, name }) => ({ id, name }));

  useIndexerTestRun.setState({
    run: {
      items: queue.map((item) => ({ ...item, state: 'waiting' })),
      startedAt: Date.now(),
      isCancelled: false,
    },
  });

  const worker = async () => {
    let next = queue.shift();

    while (next && !signal.aborted) {
      setRunItem(next.id, 'testing');

      const state = await testIndexerById(next, onSettled, signal);

      if (!state) {
        return;
      }

      setRunItem(next.id, state);
      next = queue.shift();
    }
  };

  await Promise.all(
    Array.from({ length: Math.min(CONCURRENCY, queue.length) }, worker)
  );

  if (!signal.aborted) {
    useIndexerTestRun.setState(({ run }) => ({
      run: run && { ...run, finishedAt: Date.now() },
    }));
  }
}

export function cancelIndexerTestRun() {
  controller?.abort();

  useIndexerTestRun.setState(({ run }) => ({
    run: run && {
      ...run,
      finishedAt: Date.now(),
      isCancelled: true,
      items: run.items.map((item) =>
        item.state === 'waiting' || item.state === 'testing'
          ? { ...item, state: 'cancelled' }
          : item
      ),
    },
  }));
}

export function dismissIndexerTestRun() {
  useIndexerTestRun.setState({ run: undefined });
}
