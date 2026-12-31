import { useCallback, useEffect } from 'react';
import { useDownloadCleanupOptions } from 'Activity/DownloadCleanup/downloadCleanupOptionsStore';
import { queryClient } from 'App/queryClient';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting, useExecuteCommand } from 'Commands/useCommands';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import usePrevious from 'Helpers/Hooks/usePrevious';

export type DownloadMatchState =
  | 'ready'
  | 'possible'
  | 'blocked'
  | 'inProgress'
  | 'inLibrary'
  | 'notFound';

export type DownloadMatchConfidence = 'certain' | 'likely' | 'uncertain';

export interface DownloadMatchFile {
  path: string;
  size: number;
  confidence: DownloadMatchConfidence;
  evidence?: string;
  cautions: string[];
  rejections: string[];
  libraryPath?: string;
}

export interface EpisodeDownloadMatch {
  episodeId: number;
  state: DownloadMatchState;
  message?: string;
  files: DownloadMatchFile[];
}

// Added to the files of a manual import that were found by checking the downloads folder
export interface DownloadMatchImport {
  confidence: DownloadMatchConfidence;
  evidence?: string;
  cautions: string[];
  isPreselected: boolean;
  clientName?: string;
  isSeeding: boolean;
  copyMode: 'hardLink' | 'copy';
  // Set here once the user changed the row, what was found no longer applies then
  isEdited?: boolean;
}

export interface DownloadsFolderStatus {
  path?: string;
  problem?:
    | 'noClient'
    | 'clientUnavailable'
    | 'notReadable'
    | 'empty'
    | 'other';
  message?: string;
}

export interface DownloadMatchScan {
  scannedAt: string;
  downloadsFolder: string;
  problems: string[];
  episodeCount: number;
  readyCount: number;
  possibleCount: number;
}

export interface DownloadMatchStatus {
  isScanning: boolean;
  progress?: { path: string; checked: number; total: number };
  failure?: DownloadsFolderStatus;
  scan?: DownloadMatchScan;
}

const STATUS_PATH = '/downloadmatch';
const EPISODES_PATH = '/downloadmatch/episodes';
const FOLDER_PATH = '/downloadmatch/folder';
const POLL_INTERVAL = 1000;

export function useIsCheckingDownloads() {
  return useCommandExecuting(CommandNames.FindDownloadedEpisodes);
}

export function useCheckDownloads() {
  const { downloadsFolder: chosenFolder } = useDownloadCleanupOptions();
  const executeCommand = useExecuteCommand();

  return useCallback(
    (downloadsFolder?: string) =>
      executeCommand({
        name: CommandNames.FindDownloadedEpisodes,
        downloadsFolder: downloadsFolder ?? chosenFolder,
      }),
    [executeCommand, chosenFolder]
  );
}

export function useDownloadMatchStatus() {
  const isChecking = useIsCheckingDownloads();

  return useApiQuery<DownloadMatchStatus>({
    path: STATUS_PATH,
    queryOptions: { refetchInterval: isChecking ? POLL_INTERVAL : false },
  });
}

export function useEpisodeDownloadMatches(
  queryParams: { seriesId: number } | { episodeIds: number[] },
  enabled: boolean
) {
  return useApiQuery<EpisodeDownloadMatch[]>({
    path: EPISODES_PATH,
    queryParams,
    queryOptions: { enabled },
  });
}

// Asks the download client, so only when there is no result to show
export function useDownloadsFolder(enabled: boolean) {
  const { downloadsFolder } = useDownloadCleanupOptions();

  return useApiQuery<DownloadsFolderStatus>({
    path: FOLDER_PATH,
    queryParams: { downloadsFolder: downloadsFolder || undefined },
    queryOptions: { enabled, staleTime: 60 * 1000 },
  });
}

// Loads the result again when a check or an import finishes
export function useRefreshDownloadMatches() {
  const isChecking = useIsCheckingDownloads();
  const isImporting = useCommandExecuting(CommandNames.ManualImport);
  const isExecuting = isChecking || isImporting;
  const wasExecuting = usePrevious(isExecuting);

  useEffect(() => {
    if (wasExecuting && !isExecuting) {
      [STATUS_PATH, EPISODES_PATH, FOLDER_PATH, '/wanted/missing'].forEach(
        (path) => queryClient.invalidateQueries({ queryKey: [path] })
      );
    }
  }, [wasExecuting, isExecuting]);
}
