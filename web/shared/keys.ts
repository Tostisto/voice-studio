import { useEffect } from 'react';
import { player } from './player';

const SKIP_SECONDS = 2;

export function useSpaceToRecord(toggle: () => void) {
  useEffect(() => {
    let tabbing = false;
    const onPointer = () => (tabbing = false);
    const taken = ({ target }: Event) =>
      Boolean((target as Element).closest(`input, textarea, select, summary, details, dialog, [popover]${tabbing ? ', button, a' : ''}`));
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Tab') tabbing = true;
      if (event.code !== 'Space' || taken(event)) return;
      event.preventDefault();
      event.stopPropagation();
      if (!event.repeat) toggle();
    };
    const onRelease = (event: KeyboardEvent) => {
      if (event.code === 'Space' && !taken(event)) event.preventDefault();
    };
    window.addEventListener('pointerdown', onPointer, true);
    window.addEventListener('keydown', onKey, true);
    window.addEventListener('keyup', onRelease, true);
    return () => {
      window.removeEventListener('pointerdown', onPointer, true);
      window.removeEventListener('keydown', onKey, true);
      window.removeEventListener('keyup', onRelease, true);
    };
  }, [toggle]);
}

export function useTakeKeys() {
  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      const target = event.target as Element;
      if (event.metaKey || event.ctrlKey || event.altKey) return;
      if (target.closest('input, textarea, select, dialog, [popover]')) return;
      if (event.code === 'Space' && target.closest('button, a, summary')) return;
      const { track } = player.snapshot();
      const actions: Record<string, () => void> = {
        Space: () => (track ? track.toggle() : player.step(1)),
        ArrowDown: () => player.step(1),
        ArrowUp: () => player.step(-1),
        ArrowLeft: () => track?.skip(-SKIP_SECONDS),
        ArrowRight: () => track?.skip(SKIP_SECONDS),
        KeyG: () => track?.rate('good'),
        KeyB: () => track?.rate('bad'),
      };
      const action = actions[event.code];
      if (!action) return;
      event.preventDefault();
      action();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);
}
