import classNames from 'classnames';
import React from 'react';
import { ShortcutKey, shortcuts } from 'Helpers/Hooks/useKeyboardShortcuts';
import styles from './ShortcutHint.module.css';

interface ShortcutHintProps {
  shortcutKey: ShortcutKey;
  // Shown at the end of the input before it, until that has focus or text
  isInInput?: boolean;
}

function ShortcutHint({ shortcutKey, isInInput = false }: ShortcutHintProps) {
  return (
    <kbd
      className={classNames(styles.hint, isInInput && styles.inInput)}
      aria-hidden={true}
    >
      {shortcuts[shortcutKey].key}
    </kbd>
  );
}

export default ShortcutHint;
