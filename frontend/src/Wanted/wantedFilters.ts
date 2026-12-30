import moment from 'moment';
import { useMemo } from 'react';
import { DownloadMatchState } from 'DownloadMatch/useDownloadMatch';
import { EpisodeDisplayStatus } from 'Episode/Status/episodeDisplayStatus';
import { CustomFilter, Filter, PropertyFilter } from 'Filters/Filter';
import { PageableOptions } from 'Helpers/Hooks/useOptionsStore';
import Quality from 'Quality/Quality';
import { SeriesType } from 'Series/Series';
import useSeries from 'Series/useSeries';
import { useQualityDefinitions } from 'Settings/Quality/Definition/useQualityDefinitions';
import findSelectedFilters from 'Utilities/Filter/findSelectedFilters';

export type MonitoredMode = 'monitored' | 'unmonitored' | 'all';

export interface WantedQuickFilters {
  monitored?: MonitoredMode;
  statuses?: EpisodeDisplayStatus[];
  downloadMatches?: DownloadMatchState[];
  inQueue?: boolean;
  searched?: boolean;
  seriesTypes?: SeriesType[];
  // 0 is every resolution below 720p
  resolutions?: number[];
  seriesTitle?: string;
  seasonNumbers?: number[];
  otherSeasons?: string;
  airedDays?: number;
  airedFrom?: string;
  airedTo?: string;
}

export interface WantedOptions extends PageableOptions {
  quickFilters: WantedQuickFilters;
}

export interface WantedFilterChange {
  selectedFilterKey?: string | number;
  // Merged into the current quick filters, null clears them
  quickFilters?: WantedQuickFilters | null;
}

export const DEFAULT_FILTER_KEY = 'monitored';

export function applyFilterChange(
  options: WantedOptions,
  { selectedFilterKey, quickFilters }: WantedFilterChange
): Partial<WantedOptions> {
  return {
    selectedFilterKey: selectedFilterKey ?? options.selectedFilterKey,
    quickFilters:
      quickFilters === null ? {} : { ...options.quickFilters, ...quickFilters },
  };
}

export function hasWantedFilters({
  selectedFilterKey,
  quickFilters,
}: Pick<WantedOptions, 'selectedFilterKey' | 'quickFilters'>) {
  return (
    selectedFilterKey !== DEFAULT_FILTER_KEY ||
    Object.values(quickFilters).some((value) =>
      Array.isArray(value) ? value.length > 0 : value != null && value !== ''
    )
  );
}

// Accepts single seasons and ranges, such as "12, 15-20". Ranges are limited to
// seasons that exist so a wide one doesn't end up as thousands of parameters.
export function parseSeasons(text: string, knownSeasons: number[]) {
  const seasons = new Set<number>();

  text.split(/[\s,]+/).forEach((part) => {
    const match = /^(\d{1,5})(?:-(\d{1,5}))?$/.exec(part);

    if (!match) {
      return;
    }

    const first = parseInt(match[1]);
    const last = match[2] ? parseInt(match[2]) : first;
    const inRange = knownSeasons.filter((s) => s >= first && s <= last);

    (inRange.length ? inRange : [first]).forEach((s) => seasons.add(s));
  });

  return [...seasons];
}

function toDateParam(date: string, addDays = 0) {
  const value = moment(date, 'YYYY-MM-DD', true).add(addDays, 'days');

  return value.isValid() && value.year() > 0 && value.year() < 9999
    ? value.toISOString()
    : undefined;
}

function toPropertyFilters(
  quickFilters: WantedQuickFilters,
  knownSeasons: number[],
  qualities: Quality[]
) {
  const {
    monitored,
    statuses = [],
    downloadMatches = [],
    inQueue,
    searched,
    seriesTypes = [],
    resolutions = [],
    seriesTitle = '',
    seasonNumbers = [],
    otherSeasons = '',
    airedDays,
    airedFrom,
    airedTo,
  } = quickFilters;

  const filters: PropertyFilter[] = [];

  const add = (
    key: string,
    value?: string | string[] | number[] | boolean[]
  ) => {
    if (value?.length) {
      filters.push({ key, value, type: 'equal' });
    }
  };

  if (monitored === 'all') {
    add('includeUnmonitored', [true]);
  } else if (monitored) {
    add('monitored', [monitored === 'monitored']);
  }

  add('statuses', statuses);
  add('downloadMatches', downloadMatches);
  add('inQueue', inQueue == null ? undefined : [inQueue]);
  add('searched', searched == null ? undefined : [searched]);
  add('seriesType', seriesTypes);
  add('seriesTitle', seriesTitle.trim());
  add('seasonNumbers', [
    ...new Set([...seasonNumbers, ...parseSeasons(otherSeasons, knownSeasons)]),
  ]);

  add(
    'quality',
    qualities
      .filter(({ resolution }) =>
        resolutions.includes(resolution < 720 ? 0 : resolution)
      )
      .map(({ id }) => id)
  );

  if (airedDays) {
    add(
      'airedAfter',
      moment().startOf('day').subtract(airedDays, 'days').toISOString()
    );
  } else {
    add('airedAfter', airedFrom ? toDateParam(airedFrom) : undefined);
    // The end date is included, the API excludes it
    add('airedBefore', airedTo ? toDateParam(airedTo, 1) : undefined);
  }

  return filters;
}

// Combines the filter picked in the menu with the ones on the page, the ones on
// the page win when both set the same thing.
export function useWantedFilters(
  { selectedFilterKey, quickFilters }: WantedOptions,
  filters: Filter[],
  customFilters: CustomFilter[]
) {
  const { data: series } = useSeries();
  const { data: qualityDefinitions } = useQualityDefinitions();

  const knownSeasons = useMemo(
    () => [
      ...new Set(series.flatMap((s) => s.seasons.map((x) => x.seasonNumber))),
    ],
    [series]
  );

  return useMemo(() => {
    const pageFilters = toPropertyFilters(
      quickFilters,
      knownSeasons,
      qualityDefinitions.map(({ quality }) => quality)
    );

    return [
      ...findSelectedFilters(selectedFilterKey, filters, customFilters).filter(
        ({ key }) => !pageFilters.some((f) => f.key === key)
      ),
      ...pageFilters,
    ];
  }, [
    selectedFilterKey,
    quickFilters,
    filters,
    customFilters,
    knownSeasons,
    qualityDefinitions,
  ]);
}

export function getMonitoredMode(filters: PropertyFilter[]): MonitoredMode {
  const isSet = (key: string, value: boolean) =>
    filters.some((f) => f.key === key && String(f.value) === String(value));

  if (isSet('includeUnmonitored', true)) {
    return 'all';
  }

  return isSet('monitored', false) ? 'unmonitored' : 'monitored';
}
