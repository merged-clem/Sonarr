import moment from 'moment';
import React, { Fragment, useEffect, useMemo, useRef } from 'react';
import { useCalendarOption } from 'Calendar/calendarOptionsStore';
import useCalendar, {
  useCalendarRange,
  useCalendarTime,
} from 'Calendar/useCalendar';
import ImportStatusProvider, {
  useGetEpisodeStatus,
} from 'Episode/Status/ImportStatusProvider';
import StatusReasons from 'Episode/Status/StatusReasons';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import { CalendarItem } from 'typings/Calendar';
import isBefore from 'Utilities/Date/isBefore';
import translate from 'Utilities/String/translate';
import AgendaEvent from './AgendaEvent';
import styles from './Agenda.module.css';

function AgendaEventProblems({ item }: { item: CalendarItem }) {
  const problems = useGetEpisodeStatus()(item).reasons.filter(
    ({ isProblem, isDownloadKnown, isInStatus }) =>
      (isProblem || isDownloadKnown) && !isInStatus
  );

  return problems.length ? (
    <StatusReasons
      className={styles.problems}
      reasons={problems}
      packReference="seriesPage"
    />
  ) : null;
}

function Agenda() {
  const { data, isPlaceholderData } = useCalendar();
  const { start, end } = useCalendarRange();
  const time = useCalendarTime();
  const view = useCalendarOption('view');
  const { longDateFormat } = useUiSettingsValues();
  const currentDayRef = useRef<HTMLDivElement>(null);

  // More than the visible days is loaded for the grid
  const items = useMemo(
    () =>
      data.filter(({ airDateUtc }) =>
        moment(airDateUtc).isBetween(start, end, 'day', '[]')
      ),
    [data, start, end]
  );

  // Only episodes that should have a file have something recorded to explain
  const episodeIds = useMemo(
    () =>
      items
        .filter((item) => !item.episodeFileId && isBefore(item.airDateUtc))
        .map(({ id }) => id),
    [items]
  );

  const currentDayItem = items.find(({ airDateUtc }) =>
    moment(airDateUtc).isSameOrAfter(moment(), 'day')
  );
  const currentDayItemId = currentDayItem?.id;

  // Start the month at today, like in the grid
  useEffect(() => {
    if (view === 'month') {
      currentDayRef.current?.scrollIntoView();
    }
  }, [time, view, currentDayItemId]);

  return (
    <ImportStatusProvider episodeIds={episodeIds}>
      <div className={styles.agenda}>
        {!items.length && !isPlaceholderData ? (
          <div className={styles.noEvents}>{translate('NoEpisodesAiring')}</div>
        ) : null}

        {items.map((item, index) => {
          const date = moment(item.airDateUtc);
          const previousDate =
            index > 0 ? moment(items[index - 1].airDateUtc) : null;
          const showHeader = !previousDate || !date.isSame(previousDate, 'day');

          return (
            <Fragment key={item.id}>
              {showHeader ? (
                <div
                  ref={item === currentDayItem ? currentDayRef : undefined}
                  className={styles.dayHeader}
                >
                  {date.format(longDateFormat)}
                </div>
              ) : null}

              <AgendaEvent {...item} />
              <AgendaEventProblems item={item} />
            </Fragment>
          );
        })}
      </div>
    </ImportStatusProvider>
  );
}

export default Agenda;
