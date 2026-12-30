import { SelectedFilterKey } from 'Components/Filter/Filter';
import { createOptionsStore } from 'Helpers/Hooks/useOptionsStore';
import dimensions from 'Styles/Variables/dimensions';
import {
  CalendarGridView,
  CalendarLayout,
  CalendarView,
} from './calendarViews';

export interface CalendarOptions {
  collapseMultipleEpisodes: boolean;
  showCoverArt: boolean;
  showEpisodeInformation: boolean;
  showFinaleIcon: boolean;
  showSpecialIcon: boolean;
  showCutoffUnmetIcon: boolean;
  fullColorEvents: boolean;
  selectedFilterKey: SelectedFilterKey;
  view: CalendarView;
  layout: CalendarLayout;
  // The view to go back to from the agenda, which is only a list
  gridView: CalendarGridView;
  seriesIds: number[];
}

const getDefaultView = () =>
  window.innerWidth > dimensions.breakpointSmall ? 'week' : 'day';

const { useOptions, useOption, getOptions, getOption, setOptions, setOption } =
  createOptionsStore<CalendarOptions>('calendar_options', () => {
    return {
      collapseMultipleEpisodes: false,
      showCoverArt: true,
      showEpisodeInformation: true,
      showFinaleIcon: false,
      showSpecialIcon: false,
      showCutoffUnmetIcon: false,
      fullColorEvents: false,
      selectedFilterKey: 'monitored',
      view: getDefaultView(),
      layout: 'grid',
      gridView: getDefaultView(),
      seriesIds: [],
    };
  });

export const useCalendarOptions = useOptions;
export const getCalendarOptions = getOptions;
export const setCalendarOptions = setOptions;
export const useCalendarOption = useOption;
export const getCalendarOption = getOption;
export const setCalendarOption = setOption;

export const useIsCalendarList = () => {
  const { view, layout } = useOptions();

  return view === 'agenda' || layout === 'list';
};

export const setCalendarView = (view: CalendarView) => {
  const { view: currentView, gridView } = getOptions();

  setOptions({
    view,
    gridView: currentView === 'agenda' ? gridView : currentView,
  });
};

export const setCalendarLayout = (layout: CalendarLayout) => {
  const { view, gridView } = getOptions();

  setOptions({
    layout,
    view: layout === 'grid' && view === 'agenda' ? gridView : view,
  });
};

export const toggleCalendarLayout = () => {
  const { view, layout } = getOptions();

  setCalendarLayout(view === 'agenda' || layout === 'list' ? 'grid' : 'list');
};
