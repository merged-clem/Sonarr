import { createOptionsStore } from 'Helpers/Hooks/useOptionsStore';
import { resetPage } from 'Helpers/Hooks/usePage';
import translate from 'Utilities/String/translate';
import {
  applyFilterChange,
  WantedFilterChange,
  WantedOptions,
} from 'Wanted/wantedFilters';

const { useOptions, useOption, getOptions, setOptions, setOption, setSort } =
  createOptionsStore<WantedOptions>('missing_options', () => {
    return {
      pageSize: 20,
      selectedFilterKey: 'monitored',
      quickFilters: {},
      sortKey: 'episodes.airDateUtc',
      sortDirection: 'descending',
      columns: [
        {
          name: 'series.sortTitle',
          label: () => translate('SeriesTitle'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'episodes.seasonNumber',
          label: () => translate('Season'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'episodes.episodeNumber',
          label: () => translate('Episode'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'episodes.title',
          label: () => translate('EpisodeTitle'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'episodes.airDateUtc',
          label: () => translate('AirDate'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'episodes.lastSearchTime',
          label: () => translate('LastSearched'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'status',
          label: () => translate('Status'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'actions',
          label: '',
          columnLabel: () => translate('Actions'),
          isVisible: true,
          isModifiable: 'onlyPosition',
        },
      ],
    };
  });

export const useMissingOptions = useOptions;
export const setMissingOptions = setOptions;
export const useMissingOption = useOption;
export const setMissingOption = setOption;
export const setMissingSort = setSort;

export const setMissingFilter = (change: WantedFilterChange) => {
  setOptions(applyFilterChange(getOptions(), change));
  resetPage('missing');
};
