import classNames from 'classnames';
import React, {
  PropsWithChildren,
  useCallback,
  useEffect,
  useRef,
  useState,
} from 'react';
import TextInput from 'Components/Form/TextInput';
import Icon from 'Components/Icon';
import Button from 'Components/Link/Button';
import ShortcutHint from 'Components/ShortcutHint';
import { DownloadMatchState } from 'DownloadMatch/useDownloadMatch';
import {
  EpisodeDisplayStatus,
  getDisplayStatusLabel,
} from 'Episode/Status/episodeDisplayStatus';
import { CustomFilter, Filter, PropertyFilter } from 'Filters/Filter';
import useFocusShortcut from 'Helpers/Hooks/useFocusShortcut';
import { ShortcutKey } from 'Helpers/Hooks/useKeyboardShortcuts';
import { icons, kinds, sizes } from 'Helpers/Props';
import { SeriesType } from 'Series/Series';
import { InputChanged } from 'typings/inputs';
import translate from 'Utilities/String/translate';
import {
  DEFAULT_FILTER_KEY,
  getMonitoredMode,
  hasWantedFilters,
  MonitoredMode,
  parseSeasons,
  WantedFilterChange,
  WantedQuickFilters,
} from './wantedFilters';
import styles from './WantedFilterBar.module.css';

const SEASONS = [0, 1, 2, 3, 4, 5, 6];
const AIRED_DAYS = [7, 30, 90, 365];
const RESOLUTIONS = [0, 720, 1080, 2160];

const MONITORED_MODES: { mode: MonitoredMode; label: () => string }[] = [
  { mode: 'monitored', label: () => translate('Monitored') },
  { mode: 'unmonitored', label: () => translate('Unmonitored') },
  { mode: 'all', label: () => translate('All') },
];

const SERIES_TYPES: { type: SeriesType; label: () => string }[] = [
  { type: 'standard', label: () => translate('Standard') },
  { type: 'daily', label: () => translate('Daily') },
  { type: 'anime', label: () => translate('Anime') },
];

const DOWNLOAD_MATCHES: { state: DownloadMatchState; label: () => string }[] = [
  { state: 'ready', label: () => translate('DownloadMatchFilterReady') },
  { state: 'possible', label: () => translate('DownloadMatchFilterPossible') },
];

function toggleItem<T>(items: T[] = [], item: T) {
  return items.includes(item)
    ? items.filter((i) => i !== item)
    : [...items, item];
}

function FilterGroup({
  label,
  children,
}: PropsWithChildren<{ label: string }>) {
  return (
    <div className={styles.group} role="group" aria-label={label}>
      <span className={styles.label}>{label}</span>
      <div className={styles.controls}>{children}</div>
    </div>
  );
}

interface FilterChipProps {
  label: string;
  title?: string;
  isActive: boolean;
  change: WantedQuickFilters;
  onPress: (change: WantedQuickFilters) => void;
}

function FilterChip({
  label,
  title,
  isActive,
  change,
  onPress,
}: FilterChipProps) {
  const handlePress = useCallback(() => onPress(change), [change, onPress]);

  return (
    <Button
      kind={isActive ? kinds.PRIMARY : kinds.DEFAULT}
      size={sizes.SMALL}
      title={title}
      aria-label={title}
      aria-pressed={isActive}
      onPress={handlePress}
    >
      {label}
    </Button>
  );
}

interface FilterInputProps {
  className: string;
  name: string;
  label: string;
  type?: 'text' | 'date';
  placeholder?: string;
  value?: string;
  hasError?: boolean;
  shortcutKey?: ShortcutKey;
  onCommit: (value: string) => void;
}

// Waits for a pause in typing, so the list isn't loaded for every key press
function FilterInput({
  className,
  name,
  label,
  value = '',
  shortcutKey,
  onCommit,
  ...otherProps
}: FilterInputProps) {
  const [draft, setDraft] = useState(value);
  const timeout = useRef<ReturnType<typeof setTimeout>>();
  const inputRef = useRef<HTMLInputElement>(null);

  useFocusShortcut(shortcutKey, inputRef);

  const handleChange = useCallback(
    ({ value: newValue }: InputChanged<string>) => {
      setDraft(newValue);
      clearTimeout(timeout.current);
      timeout.current = setTimeout(() => onCommit(newValue), 400);
    },
    [onCommit]
  );

  useEffect(() => {
    clearTimeout(timeout.current);
    setDraft(value);
  }, [value]);

  useEffect(() => () => clearTimeout(timeout.current), []);

  return (
    <label className={className} title={label}>
      <span className={styles.hiddenLabel}>{label}</span>
      <TextInput
        {...otherProps}
        ref={inputRef}
        className={classNames(styles.input, draft && styles.activeInput)}
        name={name}
        value={draft}
        onChange={handleChange}
      />
      {shortcutKey ? (
        <ShortcutHint shortcutKey={shortcutKey} isInInput={true} />
      ) : null}
    </label>
  );
}

interface WantedFilterBarProps {
  selectedFilterKey: string | number;
  quickFilters: WantedQuickFilters;
  activeFilters: PropertyFilter[];
  filters: Filter[];
  customFilters: CustomFilter[];
  statuses: EpisodeDisplayStatus[];
  showResolutions?: boolean;
  showDownloadMatches?: boolean;
  onChange: (change: WantedFilterChange) => void;
}

function WantedFilterBar({
  selectedFilterKey,
  quickFilters,
  activeFilters,
  filters,
  customFilters,
  statuses,
  showResolutions = false,
  showDownloadMatches = false,
  onChange,
}: WantedFilterBarProps) {
  const {
    inQueue,
    searched,
    seriesTypes,
    resolutions,
    seriesTitle,
    seasonNumbers,
    otherSeasons,
    airedDays,
    airedFrom,
    airedTo,
  } = quickFilters;

  const monitoredMode = getMonitoredMode(activeFilters);
  const isMonitoredPreset =
    selectedFilterKey === 'monitored' || selectedFilterKey === 'unmonitored';

  const menuFilter = isMonitoredPreset
    ? undefined
    : filters.find((f) => f.key === selectedFilterKey) ??
      customFilters.find((f) => f.id === selectedFilterKey);

  const setQuickFilters = useCallback(
    (changes: WantedQuickFilters) => onChange({ quickFilters: changes }),
    [onChange]
  );

  const handleMonitoredPress = useCallback(
    ({ monitored }: WantedQuickFilters) => {
      // Keep the menu in step unless it has another filter selected
      if (monitored !== 'all' && isMonitoredPreset) {
        onChange({
          selectedFilterKey: monitored,
          quickFilters: { monitored: undefined },
        });
      } else {
        setQuickFilters({ monitored });
      }
    },
    [isMonitoredPreset, onChange, setQuickFilters]
  );

  const handleSeriesTitleCommit = useCallback(
    (value: string) => setQuickFilters({ seriesTitle: value }),
    [setQuickFilters]
  );

  const handleOtherSeasonsCommit = useCallback(
    (value: string) => setQuickFilters({ otherSeasons: value }),
    [setQuickFilters]
  );

  const handleAiredFromCommit = useCallback(
    (value: string) =>
      setQuickFilters({ airedFrom: value, airedDays: undefined }),
    [setQuickFilters]
  );

  const handleAiredToCommit = useCallback(
    (value: string) =>
      setQuickFilters({ airedTo: value, airedDays: undefined }),
    [setQuickFilters]
  );

  const handleMenuFilterRemove = useCallback(
    () => onChange({ selectedFilterKey: DEFAULT_FILTER_KEY }),
    [onChange]
  );

  const handleClearPress = useCallback(
    () =>
      onChange({ selectedFilterKey: DEFAULT_FILTER_KEY, quickFilters: null }),
    [onChange]
  );

  return (
    <div className={styles.filterBar}>
      <FilterGroup label={translate('Status')}>
        {statuses.map((status) => (
          <FilterChip
            key={status}
            label={getDisplayStatusLabel(status)}
            isActive={!!quickFilters.statuses?.includes(status)}
            change={{ statuses: toggleItem(quickFilters.statuses, status) }}
            onPress={setQuickFilters}
          />
        ))}
      </FilterGroup>

      {showDownloadMatches ? (
        <FilterGroup label={translate('DownloadMatchFilter')}>
          {DOWNLOAD_MATCHES.map(({ state, label }) => (
            <FilterChip
              key={state}
              label={label()}
              isActive={!!quickFilters.downloadMatches?.includes(state)}
              change={{
                downloadMatches: toggleItem(
                  quickFilters.downloadMatches,
                  state
                ),
              }}
              onPress={setQuickFilters}
            />
          ))}
        </FilterGroup>
      ) : null}

      <FilterGroup label={translate('Monitoring')}>
        {MONITORED_MODES.map(({ mode, label }) => (
          <FilterChip
            key={mode}
            label={label()}
            isActive={monitoredMode === mode}
            change={{ monitored: mode }}
            onPress={handleMonitoredPress}
          />
        ))}
      </FilterGroup>

      <FilterGroup label={translate('Queue')}>
        <FilterChip
          label={translate('InQueue')}
          isActive={inQueue === true}
          change={{ inQueue: inQueue === true ? undefined : true }}
          onPress={setQuickFilters}
        />
        <FilterChip
          label={translate('NotInQueue')}
          isActive={inQueue === false}
          change={{ inQueue: inQueue === false ? undefined : false }}
          onPress={setQuickFilters}
        />
      </FilterGroup>

      <FilterGroup label={translate('LastSearched')}>
        <FilterChip
          label={translate('NeverSearched')}
          isActive={searched === false}
          change={{
            searched: searched === false ? undefined : false,
          }}
          onPress={setQuickFilters}
        />
        <FilterChip
          label={translate('Searched')}
          isActive={searched === true}
          change={{ searched: searched === true ? undefined : true }}
          onPress={setQuickFilters}
        />
      </FilterGroup>

      <FilterGroup label={translate('SeriesType')}>
        {SERIES_TYPES.map(({ type, label }) => (
          <FilterChip
            key={type}
            label={label()}
            isActive={!!seriesTypes?.includes(type)}
            change={{ seriesTypes: toggleItem(seriesTypes, type) }}
            onPress={setQuickFilters}
          />
        ))}
      </FilterGroup>

      {showResolutions ? (
        <FilterGroup label={translate('Resolution')}>
          {RESOLUTIONS.map((resolution) => (
            <FilterChip
              key={resolution}
              label={resolution ? `${resolution}p` : translate('ResolutionSd')}
              isActive={!!resolutions?.includes(resolution)}
              change={{
                resolutions: toggleItem(resolutions, resolution),
              }}
              onPress={setQuickFilters}
            />
          ))}
        </FilterGroup>
      ) : null}

      <FilterGroup label={translate('SeriesTitle')}>
        <FilterInput
          className={styles.seriesTitle}
          name="seriesTitle"
          label={translate('SeriesTitle')}
          placeholder={translate('SeriesTitleFilterPlaceholder')}
          value={seriesTitle}
          shortcutKey="focusPageFilter"
          onCommit={handleSeriesTitleCommit}
        />
      </FilterGroup>

      <FilterGroup label={translate('Season')}>
        {SEASONS.map((season) => (
          <FilterChip
            key={season}
            label={season ? String(season) : translate('Specials')}
            title={season ? `${translate('Season')} ${season}` : undefined}
            isActive={!!seasonNumbers?.includes(season)}
            change={{
              seasonNumbers: toggleItem(seasonNumbers, season),
            }}
            onPress={setQuickFilters}
          />
        ))}
        <FilterInput
          className={styles.otherSeasons}
          name="otherSeasons"
          label={translate('OtherSeasons')}
          placeholder={translate('OtherSeasonsPlaceholder')}
          value={otherSeasons}
          hasError={!!otherSeasons && !parseSeasons(otherSeasons, []).length}
          onCommit={handleOtherSeasonsCommit}
        />
      </FilterGroup>

      <FilterGroup label={translate('AirDate')}>
        {AIRED_DAYS.map((days) => (
          <FilterChip
            key={days}
            label={translate('AiredLastDays', { days })}
            isActive={airedDays === days}
            change={{
              airedDays: airedDays === days ? undefined : days,
              airedFrom: undefined,
              airedTo: undefined,
            }}
            onPress={setQuickFilters}
          />
        ))}
        <FilterInput
          className={styles.date}
          name="airedFrom"
          type="date"
          label={translate('AiredFrom')}
          value={airedFrom}
          onCommit={handleAiredFromCommit}
        />
        <span aria-hidden={true}>–</span>
        <FilterInput
          className={styles.date}
          name="airedTo"
          type="date"
          label={translate('AiredTo')}
          value={airedTo}
          onCommit={handleAiredToCommit}
        />
      </FilterGroup>

      {menuFilter ? (
        <FilterGroup label={translate('Filter')}>
          <Button
            kind={kinds.PRIMARY}
            size={sizes.SMALL}
            title={translate('Remove')}
            onPress={handleMenuFilterRemove}
          >
            {typeof menuFilter.label === 'function'
              ? menuFilter.label()
              : menuFilter.label}
            <Icon name={icons.CLOSE} size={11} />
          </Button>
        </FilterGroup>
      ) : null}

      {hasWantedFilters({ selectedFilterKey, quickFilters }) ? (
        <Button
          className={styles.clear}
          kind={kinds.DEFAULT}
          size={sizes.SMALL}
          onPress={handleClearPress}
        >
          <Icon name={icons.CLOSE} size={11} />
          {translate('ClearAllFilters')}
        </Button>
      ) : null}
    </div>
  );
}

export default WantedFilterBar;
