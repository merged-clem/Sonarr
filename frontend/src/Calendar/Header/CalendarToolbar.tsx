import React, { useCallback } from 'react';
import {
  setCalendarLayout,
  useIsCalendarList,
} from 'Calendar/calendarOptionsStore';
import { CalendarLayout } from 'Calendar/calendarViews';
import Icon, { IconName } from 'Components/Icon';
import Link from 'Components/Link/Link';
import ShortcutHint from 'Components/ShortcutHint';
import { icons } from 'Helpers/Props';
import translate from 'Utilities/String/translate';
import CalendarSeriesFilter from './CalendarSeriesFilter';
import styles from './CalendarToolbar.module.css';

interface LayoutButtonProps {
  layout: CalendarLayout;
  label: string;
  iconName: IconName;
  isSelected: boolean;
}

function LayoutButton({
  layout,
  label,
  iconName,
  isSelected,
}: LayoutButtonProps) {
  const handlePress = useCallback(() => setCalendarLayout(layout), [layout]);

  return (
    <Link
      className={styles.layoutButton}
      aria-pressed={isSelected}
      onPress={handlePress}
    >
      <Icon name={iconName} size={14} />
      {label}
    </Link>
  );
}

function CalendarToolbar() {
  const isList = useIsCalendarList();

  return (
    <div className={styles.toolbar}>
      <CalendarSeriesFilter />

      <div
        className={styles.layoutButtons}
        role="group"
        aria-label={translate('CalendarLayout')}
      >
        <LayoutButton
          layout="grid"
          label={translate('Grid')}
          iconName={icons.POSTER}
          isSelected={!isList}
        />

        <LayoutButton
          layout="list"
          label={translate('List')}
          iconName={icons.OVERVIEW}
          isSelected={isList}
        />

        <ShortcutHint shortcutKey="toggleCalendarLayout" />
      </div>
    </div>
  );
}

export default CalendarToolbar;
