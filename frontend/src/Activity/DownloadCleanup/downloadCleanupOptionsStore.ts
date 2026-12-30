import { createOptionsStore } from 'Helpers/Hooks/useOptionsStore';
import { SortDirection } from 'Helpers/Props/sortDirections';

interface DownloadCleanupOptions {
  // Undefined until changed, the server suggests folders until then
  downloadsFolder?: string;
  libraryFolders?: string[];
  sortKey: string;
  sortDirection: SortDirection;
}

const { useOptions, setOptions, setSort } =
  createOptionsStore<DownloadCleanupOptions>(
    'download_cleanup_options',
    () => ({
      sortKey: 'bytesFreed',
      sortDirection: 'descending',
    })
  );

export const useDownloadCleanupOptions = useOptions;
export const setDownloadCleanupOptions = setOptions;
export const setDownloadCleanupSort = setSort;
