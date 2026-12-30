import { createOptionsStore } from 'Helpers/Hooks/useOptionsStore';
import { resetPage } from 'Helpers/Hooks/usePage';
import translate from 'Utilities/String/translate';
import {
  applyFilterChange,
  WantedFilterChange,
  WantedOptions,
} from 'Wanted/wantedFilters';

const { useOptions, useOption, getOptions, setOptions, setOption, setSort } =
  createOptionsStore<WantedOptions>('cutoffUnmet_options', () => {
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
          name: 'languages',
          label: () => translate('Languages'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'quality',
          label: () => translate('Quality'),
          isSortable: true,
          isVisible: true,
        },
        {
          name: 'audioInfo',
          label: () => translate('AudioInfo'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'videoCodec',
          label: () => translate('VideoCodec'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'videoDynamicRangeType',
          label: () => translate('VideoDynamicRange'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'audioLanguages',
          label: () => translate('AudioLanguages'),
          isSortable: true,
          isVisible: false,
        },
        {
          name: 'subtitleLanguages',
          label: () => translate('SubtitleLanguages'),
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

export const useCutoffUnmetOptions = useOptions;
export const setCutoffUnmetOptions = setOptions;
export const useCutoffUnmetOption = useOption;
export const setCutoffUnmetOption = setOption;
export const setCutoffUnmetSort = setSort;

export const setCutoffUnmetFilter = (change: WantedFilterChange) => {
  setOptions(applyFilterChange(getOptions(), change));
  resetPage('cutoffUnmet');
};
