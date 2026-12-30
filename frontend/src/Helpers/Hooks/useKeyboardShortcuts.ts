import Mousetrap, { MousetrapInstance } from 'mousetrap';
import { useCallback, useEffect, useMemo, useRef } from 'react';
import translate from 'Utilities/String/translate';

export interface Shortcut {
  key: string;
  name: string;
  // Acts on the page, so it's ignored while a modal covers it
  isPage?: boolean;
}

interface BindingOptions {
  isGlobal?: boolean;
}

const definitions = {
  openKeyboardShortcutsModal: {
    key: '?',
    get name() {
      return translate('KeyboardShortcutsOpenModal');
    },
  },

  closeModal: {
    key: 'Esc',
    get name() {
      return translate('KeyboardShortcutsCloseModal');
    },
  },

  acceptConfirmModal: {
    key: 'Enter',
    get name() {
      return translate('KeyboardShortcutsConfirmModal');
    },
  },

  focusSeriesSearchInput: {
    key: 's',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsFocusSearchBox');
    },
  },

  focusPageFilter: {
    key: 'f',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsFocusPageFilter');
    },
  },

  saveSettings: {
    key: 'mod+s',
    get name() {
      return translate('KeyboardShortcutsSaveSettings');
    },
  },

  toggleCalendarLayout: {
    key: 'v',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsCalendarLayout');
    },
  },

  calendarMonth: {
    key: 'm',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsCalendarMonth');
    },
  },

  calendarWeek: {
    key: 'w',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsCalendarWeek');
    },
  },

  calendarForecast: {
    key: 'o',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsCalendarForecast');
    },
  },

  calendarDay: {
    key: 'd',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsCalendarDay');
    },
  },

  calendarAgenda: {
    key: 'a',
    isPage: true,
    get name() {
      return translate('KeyboardShortcutsCalendarAgenda');
    },
  },
};

export type ShortcutKey = keyof typeof definitions;

export const shortcuts: Record<ShortcutKey, Shortcut> = definitions;

const pageKeys = Object.values(shortcuts)
  .filter(({ isPage }) => isPage)
  .map(({ key }) => key);

function useKeyboardShortcuts() {
  const bindings = useRef<Record<string, BindingOptions>>({});
  const mouseTrap = useRef<MousetrapInstance | null>();

  const handleStop = useCallback(
    (_e: Mousetrap.ExtendedKeyboardEvent, element: Element, combo: string) => {
      const binding = bindings.current[combo];

      if (
        pageKeys.includes(combo) &&
        document.querySelector('[aria-modal="true"]')
      ) {
        return true;
      }

      if (!binding || binding.isGlobal) {
        return false;
      }

      return (
        element.tagName === 'INPUT' ||
        element.tagName === 'SELECT' ||
        element.tagName === 'TEXTAREA' ||
        ('contentEditable' in element && element.contentEditable === 'true')
      );
    },
    []
  );

  const bindShortcut = useCallback(
    (
      shortcutKey: ShortcutKey,
      callback: (e: Mousetrap.ExtendedKeyboardEvent, combo: string) => void,
      options: BindingOptions = {}
    ) => {
      const shortcut = shortcuts[shortcutKey];

      mouseTrap.current?.bind(shortcut.key, callback);
      bindings.current[shortcut.key] = options;
    },
    []
  );

  const unbindShortcut = useCallback((shortcutKey: ShortcutKey) => {
    const shortcut = shortcuts[shortcutKey];

    delete bindings.current[shortcut.key];
    mouseTrap.current?.unbind(shortcut.key);
  }, []);

  useEffect(() => {
    mouseTrap.current = new Mousetrap();
    mouseTrap.current.stopCallback = handleStop;

    const localMouseTrap = mouseTrap.current;

    return () => {
      const keys = Object.keys(bindings.current);

      if (!keys.length) {
        return;
      }

      keys.forEach((binding) => {
        localMouseTrap.unbind(binding);
      });

      bindings.current = {};
      mouseTrap.current = null;
    };
  }, [handleStop]);

  return useMemo(
    () => ({ bindShortcut, unbindShortcut }),
    [bindShortcut, unbindShortcut]
  );
}

export default useKeyboardShortcuts;
