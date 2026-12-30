import classNames from 'classnames';
import React, {
  ChangeEvent,
  KeyboardEvent,
  MouseEvent,
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
} from 'react';
import { setCalendarOption } from 'Calendar/calendarOptionsStore';
import { useCalendarFilterSeries } from 'Calendar/useCalendar';
import Icon from 'Components/Icon';
import Link from 'Components/Link/Link';
import ShortcutHint from 'Components/ShortcutHint';
import useFocusShortcut from 'Helpers/Hooks/useFocusShortcut';
import { icons } from 'Helpers/Props';
import useSeries from 'Series/useSeries';
import translate from 'Utilities/String/translate';
import styles from './CalendarSeriesFilter.module.css';

const MAX_SUGGESTIONS = 50;

// Ignores case, accents and punctuation, "greys" finds "Grey's Anatomy"
function normalize(text: string) {
  return text
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\p{M}'’.]/gu, '')
    .replace(/&/g, ' and ')
    .replace(/[^\p{L}\p{N}]+/gu, ' ')
    .trim();
}

// Lower is better, titles starting with the query go first
function getRank(titles: string[], query: string) {
  return Math.min(
    ...titles.map((title) => {
      if (title.startsWith(query)) {
        return 0;
      }

      if (title.includes(` ${query}`)) {
        return 1;
      }

      return title.includes(query) ? 2 : Infinity;
    })
  );
}

function useSuggestions(value: string, selectedIds: number[]) {
  const { data: allSeries } = useSeries();

  const candidates = useMemo(() => {
    return (allSeries ?? [])
      .map(({ id, title, sortTitle, alternateTitles }) => ({
        id,
        title,
        sortTitle,
        titles: [title, ...(alternateTitles ?? []).map((t) => t.title)].map(
          normalize
        ),
      }))
      .sort((a, b) => a.sortTitle.localeCompare(b.sortTitle));
  }, [allSeries]);

  return useMemo(() => {
    const query = normalize(value);

    if (!query) {
      return [];
    }

    return candidates
      .filter(({ id }) => !selectedIds.includes(id))
      .map((series) => ({ series, rank: getRank(series.titles, query) }))
      .filter(({ rank }) => rank < Infinity)
      .sort((a, b) => a.rank - b.rank)
      .slice(0, MAX_SUGGESTIONS)
      .map(({ series }) => series);
  }, [value, candidates, selectedIds]);
}

interface SelectedSeriesProps {
  id: number;
  title: string;
  onRemove: (id: number) => void;
}

function SelectedSeries({ id, title, onRemove }: SelectedSeriesProps) {
  const label = translate('RemoveSeriesFromFilter', { title });
  const handlePress = useCallback(() => onRemove(id), [id, onRemove]);

  return (
    <Link
      className={styles.series}
      title={label}
      aria-label={label}
      onPress={handlePress}
    >
      <span className={styles.seriesTitle}>{title}</span>
      <Icon name={icons.CLOSE} size={11} />
    </Link>
  );
}

interface SuggestionProps {
  elementId: string;
  id: number;
  title: string;
  isActive: boolean;
  onSelect: (id: number) => void;
}

function Suggestion({
  elementId,
  id,
  title,
  isActive,
  onSelect,
}: SuggestionProps) {
  const ref = useRef<HTMLDivElement>(null);
  const handleClick = useCallback(() => onSelect(id), [id, onSelect]);

  useEffect(() => {
    if (isActive) {
      ref.current?.scrollIntoView({ block: 'nearest' });
    }
  }, [isActive]);

  return (
    <div
      ref={ref}
      id={elementId}
      className={classNames(
        styles.suggestion,
        isActive && styles.isHighlighted
      )}
      role="option"
      aria-selected={isActive}
      onClick={handleClick}
    >
      {title}
    </div>
  );
}

function CalendarSeriesFilter() {
  const [value, setValue] = useState('');
  const [activeIndex, setActiveIndex] = useState(0);

  const inputRef = useRef<HTMLInputElement>(null);
  const listId = useId();

  const selectedSeries = useCalendarFilterSeries();
  const selectedIds = useMemo(
    () => selectedSeries.map(({ id }) => id),
    [selectedSeries]
  );
  const suggestions = useSuggestions(value, selectedIds);
  const isOpen = value.trim().length > 0;

  useFocusShortcut('focusPageFilter', inputRef);

  const setSelectedIds = useCallback((seriesIds: number[]) => {
    setCalendarOption('seriesIds', seriesIds);
    inputRef.current?.focus();
  }, []);

  const handleSelect = useCallback(
    (id: number) => {
      setSelectedIds([...selectedIds, id]);
      setValue('');
    },
    [selectedIds, setSelectedIds]
  );

  const handleRemove = useCallback(
    (id: number) => setSelectedIds(selectedIds.filter((i) => i !== id)),
    [selectedIds, setSelectedIds]
  );

  const handleChange = useCallback((event: ChangeEvent<HTMLInputElement>) => {
    setValue(event.target.value);
    setActiveIndex(0);
  }, []);

  const handleKeyDown = useCallback(
    (event: KeyboardEvent<HTMLElement>) => {
      if (event.nativeEvent.isComposing) {
        return;
      }

      if (event.key === 'Enter' && suggestions.length) {
        event.preventDefault();
        handleSelect(suggestions[activeIndex].id);
      } else if (event.key === 'ArrowDown' && suggestions.length) {
        event.preventDefault();
        setActiveIndex((activeIndex + 1) % suggestions.length);
      } else if (event.key === 'ArrowUp' && suggestions.length) {
        event.preventDefault();
        setActiveIndex(
          (activeIndex - 1 + suggestions.length) % suggestions.length
        );
      } else if (event.key === 'Backspace' && !value && selectedIds.length) {
        setSelectedIds(selectedIds.slice(0, -1));
      }
    },
    [activeIndex, suggestions, value, selectedIds, handleSelect, setSelectedIds]
  );

  const handleBlur = useCallback(() => setValue(''), []);

  const handleClearPress = useCallback(
    () => setSelectedIds([]),
    [setSelectedIds]
  );

  // Keeps the focus in the input
  const handleDropdownMouseDown = useCallback((event: MouseEvent) => {
    event.preventDefault();
  }, []);

  return (
    <div
      className={classNames(
        styles.filter,
        !!selectedIds.length && styles.hasSeries
      )}
    >
      <div className={styles.inputContainer}>
        <Icon className={styles.icon} name={icons.FILTER} size={14} />

        {selectedSeries.map(({ id, title }) => (
          <SelectedSeries
            key={id}
            id={id}
            title={title}
            onRemove={handleRemove}
          />
        ))}

        <div className={styles.inputWrapper}>
          <input
            ref={inputRef}
            className={styles.input}
            type="text"
            name="calendarSeriesFilter"
            value={value}
            placeholder={translate('FilterSeriesPlaceholder')}
            role="combobox"
            aria-label={translate('FilterSeriesPlaceholder')}
            aria-autocomplete="list"
            aria-expanded={isOpen}
            aria-controls={isOpen ? listId : undefined}
            aria-activedescendant={
              suggestions.length ? `${listId}-${activeIndex}` : undefined
            }
            autoComplete="off"
            spellCheck={false}
            onChange={handleChange}
            onKeyDown={handleKeyDown}
            onBlur={handleBlur}
          />
          <ShortcutHint shortcutKey="focusPageFilter" isInInput={true} />
        </div>

        {selectedIds.length ? (
          <Link
            className={styles.clear}
            title={translate('ClearSeriesFilter')}
            aria-label={translate('ClearSeriesFilter')}
            onPress={handleClearPress}
          >
            <Icon name={icons.CLOSE} size={14} />
          </Link>
        ) : null}
      </div>

      {isOpen ? (
        <div
          id={listId}
          className={styles.dropdown}
          role="listbox"
          aria-label={translate('FilterSeriesPlaceholder')}
          onMouseDown={handleDropdownMouseDown}
        >
          {suggestions.map(({ id, title }, index) => (
            <Suggestion
              key={id}
              elementId={`${listId}-${index}`}
              id={id}
              title={title}
              isActive={index === activeIndex}
              onSelect={handleSelect}
            />
          ))}

          {suggestions.length ? null : (
            <div className={styles.noResults}>
              {translate('NoResultsFound')}
            </div>
          )}
        </div>
      ) : null}
    </div>
  );
}

export default CalendarSeriesFilter;
