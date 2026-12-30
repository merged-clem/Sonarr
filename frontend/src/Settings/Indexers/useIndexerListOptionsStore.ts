import { createOptionsStore } from 'Helpers/Hooks/useOptionsStore';
import { SortDirection } from 'Helpers/Props/sortDirections';

export interface IndexerListOptions {
  sortKey: string;
  sortDirection: SortDirection;
}

const { useOptions, setSort } = createOptionsStore<IndexerListOptions>(
  'indexer_list_options',
  () => {
    return {
      sortKey: 'name',
      sortDirection: 'ascending',
    };
  }
);

export const useIndexerListOptions = useOptions;
export const setIndexerListSort = setSort;
