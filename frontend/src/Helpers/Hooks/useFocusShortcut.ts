import { RefObject, useEffect } from 'react';
import useKeyboardShortcuts, { ShortcutKey } from './useKeyboardShortcuts';

// Focuses the input with the shortcut and leaves it with Escape
function useFocusShortcut(
  shortcutKey: ShortcutKey | undefined,
  inputRef: RefObject<HTMLInputElement>
) {
  const { bindShortcut, unbindShortcut } = useKeyboardShortcuts();

  useEffect(() => {
    const input = inputRef.current;

    if (!shortcutKey || !input) {
      return;
    }

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape' && !event.isComposing) {
        input.blur();
      }
    };

    bindShortcut(shortcutKey, (event) => {
      event.preventDefault();
      input.focus();
      input.select();
    });

    input.addEventListener('keydown', handleKeyDown);

    return () => {
      unbindShortcut(shortcutKey);
      input.removeEventListener('keydown', handleKeyDown);
    };
  }, [shortcutKey, inputRef, bindShortcut, unbindShortcut]);
}

export default useFocusShortcut;
