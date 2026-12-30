import { useEffect } from 'react';
import { useAppDimension } from 'App/appStore';
import useKeyboardShortcuts, {
  ShortcutKey,
} from 'Helpers/Hooks/useKeyboardShortcuts';
import { setCalendarView, toggleCalendarLayout } from './calendarOptionsStore';
import { CalendarView } from './calendarViews';

export const VIEW_SHORTCUTS: Record<CalendarView, ShortcutKey> = {
  month: 'calendarMonth',
  week: 'calendarWeek',
  forecast: 'calendarForecast',
  day: 'calendarDay',
  agenda: 'calendarAgenda',
};

function useCalendarShortcuts() {
  const { bindShortcut, unbindShortcut } = useKeyboardShortcuts();
  const isSmallScreen = useAppDimension('isSmallScreen');

  useEffect(() => {
    // The month doesn't fit on a small screen, it isn't in the menu there either
    const views = (Object.keys(VIEW_SHORTCUTS) as CalendarView[]).filter(
      (view) => view !== 'month' || !isSmallScreen
    );

    bindShortcut('toggleCalendarLayout', toggleCalendarLayout);
    views.forEach((view) => {
      bindShortcut(VIEW_SHORTCUTS[view], () => setCalendarView(view));
    });

    return () => {
      unbindShortcut('toggleCalendarLayout');
      views.forEach((view) => unbindShortcut(VIEW_SHORTCUTS[view]));
    };
  }, [isSmallScreen, bindShortcut, unbindShortcut]);
}

export default useCalendarShortcuts;
