import { useEffect } from 'react';
import CommandNames from 'Commands/CommandNames';
import { useCommandExecuting } from 'Commands/useCommands';
import useApiMutation from 'Helpers/Hooks/useApiMutation';
import useApiQuery from 'Helpers/Hooks/useApiQuery';
import usePrevious from 'Helpers/Hooks/usePrevious';
import { Kind } from 'Helpers/Props/kinds';
import translate from 'Utilities/String/translate';

export type CleanupStatus =
  | 'linked'
  | 'copy'
  | 'notInLibrary'
  | 'downloading'
  | 'needsChecking';

export type CleanupFileStatus =
  | 'linked'
  | 'copy'
  | 'notInLibrary'
  | 'extra'
  | 'incomplete'
  | 'archive'
  | 'symbolicLink'
  | 'unreadable'
  | 'unverified';

export interface CleanupReason {
  reason: string;
  message: string;
}

export interface CleanupFile {
  relativePath: string;
  size: number;
  status: CleanupFileStatus;
  libraryPath?: string;
}

export interface CleanupDownload {
  id: string;
  path: string;
  status: CleanupStatus;
  size: number;
  bytesFreed: number;
  canRemove: boolean;
  reasons: CleanupReason[];
  files: CleanupFile[];
  clientName?: string;
  isSeeding: boolean;
  ratio?: number;
}

export interface CleanupScan {
  id: string;
  scannedAt: string;
  downloadsFolder: string;
  libraryFolders: string[];
  isComplete: boolean;
  problems: string[];
  downloads: CleanupDownload[];
}

interface CleanupState {
  isScanning: boolean;
  isRemoving: boolean;
  error?: string;
  progress?: { path: string; checked: number; total: number };
  scan?: CleanupScan;
  lastRemoval?: {
    id: string;
    isRemoved: boolean;
    bytesFreed: number;
    problem?: CleanupReason;
  }[];
}

interface CleanupDefaults {
  downloadsFolder?: string;
  libraryFolders: string[];
  otherFolders: string[];
}

export interface CleanupPreview {
  downloads: CleanupDownload[];
  refused: CleanupDownload[];
  bytesFreed: number;
}

export const STATUSES: {
  status: CleanupStatus;
  kind: Extract<Kind, 'success' | 'info' | 'warning' | 'danger' | 'default'>;
  label: () => string;
  description: () => string;
}[] = [
  {
    status: 'linked',
    kind: 'success',
    label: () => translate('DownloadCleanupStatusLinked'),
    description: () => translate('DownloadCleanupStatusLinkedDescription'),
  },
  {
    status: 'copy',
    kind: 'info',
    label: () => translate('DownloadCleanupStatusCopy'),
    description: () => translate('DownloadCleanupStatusCopyDescription'),
  },
  {
    status: 'notInLibrary',
    kind: 'danger',
    label: () => translate('DownloadCleanupStatusNotInLibrary'),
    description: () =>
      translate('DownloadCleanupStatusNotInLibraryDescription'),
  },
  {
    status: 'downloading',
    kind: 'default',
    label: () => translate('DownloadCleanupStatusDownloading'),
    description: () => translate('DownloadCleanupStatusDownloadingDescription'),
  },
  {
    status: 'needsChecking',
    kind: 'warning',
    label: () => translate('DownloadCleanupStatusNeedsChecking'),
    description: () =>
      translate('DownloadCleanupStatusNeedsCheckingDescription'),
  },
];

const POLL_INTERVAL = 1000;

export default function useDownloadCleanup() {
  const isScanExecuting = useCommandExecuting(CommandNames.ScanDownloads);
  const isRemoveExecuting = useCommandExecuting(CommandNames.RemoveDownloads);
  const isExecuting = isScanExecuting || isRemoveExecuting;
  const wasExecuting = usePrevious(isExecuting);

  const result = useApiQuery<CleanupState>({
    path: '/downloadcleanup',
    queryOptions: { refetchInterval: isExecuting ? POLL_INTERVAL : false },
  });

  const { refetch } = result;

  useEffect(() => {
    if (wasExecuting && !isExecuting) {
      refetch();
    }
  }, [wasExecuting, isExecuting, refetch]);

  return { ...result, isScanExecuting, isRemoveExecuting };
}

export const useDownloadCleanupDefaults = () =>
  useApiQuery<CleanupDefaults>({
    path: '/downloadcleanup/defaults',
    queryOptions: { staleTime: 5 * 60 * 1000 },
  });

export const useDownloadCleanupPreview = () =>
  useApiMutation<CleanupPreview, { scanId: string; downloadIds: string[] }>({
    method: 'POST',
    path: '/downloadcleanup/preview',
  });
