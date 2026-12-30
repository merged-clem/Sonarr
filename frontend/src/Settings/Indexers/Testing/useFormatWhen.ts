import { useCallback } from 'react';
import { useUiSettingsValues } from 'Settings/UI/useUiSettings';
import getRelativeDate from 'Utilities/Date/getRelativeDate';

// Short enough for a narrow column: only the time for today
export default function useFormatWhen() {
  const { shortDateFormat, showRelativeDates, timeFormat } =
    useUiSettingsValues();

  return useCallback(
    (date: string) =>
      getRelativeDate({
        date,
        shortDateFormat,
        showRelativeDates,
        timeFormat,
        includeTime: true,
        timeForToday: true,
      }),
    [shortDateFormat, showRelativeDates, timeFormat]
  );
}
