import React, {
  createContext,
  PropsWithChildren,
  useCallback,
  useContext,
  useEffect,
  useMemo,
} from 'react';
import QueueDetailsProvider, {
  useIsQueueDetailsLoaded,
  useQueueDetails,
} from 'Activity/Queue/Details/QueueDetailsProvider';
import { queryClient } from 'App/queryClient';
import CommandNames from 'Commands/CommandNames';
import { useCommands } from 'Commands/useCommands';
import { DownloadCheck } from 'DownloadMatch/getDownloadMatchReason';
import {
  EpisodeDownloadMatch,
  useDownloadMatchStatus,
  useDownloadsFolder,
  useEpisodeDownloadMatches,
  useIsCheckingDownloads,
  useRefreshDownloadMatches,
} from 'DownloadMatch/useDownloadMatch';
import Episode from 'Episode/Episode';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { HistoryEventType } from 'typings/History';
import { isCommandExecuting } from 'Utilities/Command';
import { EpisodeDisplayStatus } from './episodeDisplayStatus';
import getEpisodeStatus, { EpisodeStatusInfo } from './getEpisodeStatus';

export interface EpisodeLastHistory {
  episodeId: number;
  eventType: HistoryEventType;
  displayStatus?: EpisodeDisplayStatus;
  date: string;
  sourceTitle?: string;
  downloadClient?: string;
  message?: string;
  reason?: string;
}

export interface UnimportedFile {
  relativePath: string;
  episodeIds: number[];
  checked?: string;
  reasons: string[];
}

export interface SeriesFilesStatus {
  scanSkippedReason?: 'rootFolderDoesNotExist' | 'rootFolderIsEmpty';
  rootFolderPath?: string;
  unimportedFiles: UnimportedFile[];
}

interface ImportStatusContextValue {
  // Undefined until loaded, nothing can be said about the history before that
  history?: ReadonlyMap<number, EpisodeLastHistory>;
  files?: SeriesFilesStatus;
  isFilesError: boolean;
  // Episodes that aren't in here weren't looked for
  downloadMatches?: ReadonlyMap<number, EpisodeDownloadMatch>;
  // Undefined until loaded
  downloadCheck?: DownloadCheck;
}

type ImportStatusProviderProps =
  | { seriesId: number; episodeIds?: never }
  | { seriesId?: never; episodeIds: number[] };

const HISTORY_PATH = '/importstatus/history';
const FILES_PATH = '/importstatus/files';

const SEARCH_COMMANDS: string[] = [
  CommandNames.EpisodeSearch,
  CommandNames.SeasonSearch,
  CommandNames.SeriesSearch,
];

const ImportStatusContext = createContext<ImportStatusContextValue>({
  isFilesError: false,
});

function useDownloadCheck(
  queryParams: { seriesId: number } | { episodeIds: number[] },
  isEnabled: boolean
) {
  useRefreshDownloadMatches();

  const isChecking = useIsCheckingDownloads();
  const { data: status } = useDownloadMatchStatus();
  const scan = status?.scan;
  const { data: folder } = useDownloadsFolder(
    isEnabled && !!status && !scan && !status.isScanning
  );
  const { data: matches } = useEpisodeDownloadMatches(
    queryParams,
    isEnabled && !!scan
  );

  return useMemo(() => {
    const downloadMatches =
      scan && matches
        ? new Map(matches.map((match) => [match.episodeId, match]))
        : undefined;
    const isKnown = scan
      ? !!matches
      : !!folder || isChecking || !!status?.isScanning;

    return {
      downloadMatches,
      downloadCheck: isKnown
        ? {
            checkedAt: scan?.scannedAt,
            isPartial: !!scan?.problems.length,
            isUnavailable:
              !scan &&
              !isChecking &&
              !status?.isScanning &&
              !!(folder?.problem ?? status?.failure),
          }
        : undefined,
    };
  }, [scan, matches, folder, isChecking, status?.isScanning, status?.failure]);
}

export function refreshImportStatus() {
  [HISTORY_PATH, FILES_PATH].forEach((path) => {
    queryClient.invalidateQueries(
      { queryKey: [path] },
      { cancelRefetch: false }
    );
  });
}

function ImportStatusProvider({
  seriesId,
  episodeIds,
  children,
}: PropsWithChildren<ImportStatusProviderProps>) {
  const queue = useQueueDetails();
  const { data: commands } = useCommands();

  const { data: history } = useApiQuery<EpisodeLastHistory[]>({
    path: HISTORY_PATH,
    queryParams: seriesId === undefined ? { episodeIds } : { seriesId },
    queryOptions: {
      enabled: seriesId !== undefined || !!episodeIds?.length,
    },
  });

  const { data: files, isError: isFilesError } = useApiQuery<SeriesFilesStatus>(
    {
      path: FILES_PATH,
      queryParams: { seriesId },
      queryOptions: { enabled: seriesId !== undefined },
    }
  );

  const { downloadMatches, downloadCheck } = useDownloadCheck(
    seriesId === undefined ? { episodeIds } : { seriesId },
    seriesId !== undefined || !!episodeIds?.length
  );

  // A download leaving the queue is when its outcome ends up in history
  const queueKey = queue
    .map(({ id, trackedDownloadState }) => `${id}-${trackedDownloadState}`)
    .join();
  const previousQueueKey = usePrevious(queueKey);

  useEffect(() => {
    if (previousQueueKey && previousQueueKey !== queueKey) {
      queryClient.invalidateQueries({ queryKey: [HISTORY_PATH] });
    }
  }, [queueKey, previousQueueKey]);

  const isSearching = commands.some(
    (command) =>
      SEARCH_COMMANDS.includes(command.name) && isCommandExecuting(command)
  );
  const wasSearching = usePrevious(isSearching);

  // The last search time isn't pushed to the UI
  useEffect(() => {
    if (wasSearching && !isSearching && seriesId !== undefined) {
      queryClient.invalidateQueries({ queryKey: ['/episode'] });
    }
  }, [isSearching, wasSearching, seriesId]);

  const value = useMemo(
    () => ({
      history: history && new Map(history.map((h) => [h.episodeId, h])),
      files,
      isFilesError,
      downloadMatches,
      downloadCheck,
    }),
    [history, files, isFilesError, downloadMatches, downloadCheck]
  );

  return (
    <ImportStatusContext.Provider value={value}>
      {children}
    </ImportStatusContext.Provider>
  );
}

export default ImportStatusProvider;

export function EpisodesStatusProvider({
  episodeIds,
  children,
}: PropsWithChildren<{ episodeIds: number[] }>) {
  return (
    <QueueDetailsProvider episodeIds={episodeIds}>
      <ImportStatusProvider episodeIds={episodeIds}>
        {children}
      </ImportStatusProvider>
    </QueueDetailsProvider>
  );
}

export function useImportStatus() {
  return useContext(ImportStatusContext);
}

export function useGetEpisodeStatus() {
  const { history, files, downloadMatches, downloadCheck } = useImportStatus();
  const queue = useQueueDetails();
  const isQueueLoaded = useIsQueueDetailsLoaded();

  return useCallback(
    (episode: Episode): EpisodeStatusInfo =>
      getEpisodeStatus(episode, {
        queueItems: queue.filter(
          (item) =>
            item.trackedDownloadState !== 'imported' &&
            item.episodeIds.includes(episode.id)
        ),
        files:
          files?.unimportedFiles.filter((file) =>
            file.episodeIds.includes(episode.id)
          ) ?? [],
        history: history?.get(episode.id),
        isHistoryKnown: !!history && isQueueLoaded,
        downloadMatch: downloadMatches?.get(episode.id),
        downloadCheck,
      }),
    [history, files, queue, isQueueLoaded, downloadMatches, downloadCheck]
  );
}
