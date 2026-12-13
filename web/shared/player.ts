import type { Rating } from './api';

export interface Track {
  element: () => HTMLElement | null;
  toggle: () => void;
  pause: () => void;
  skip: (seconds: number) => void;
  setRate: (rate: number) => void;
  rate: (value: Rating) => void;
}

const SPEEDS = [1, 1.25, 1.5, 0.75];
const tracks = new Set<Track>();
const listeners = new Set<() => void>();
let state: { track: Track | null; speed: number } = { track: null, speed: 1 };

function publish(next: Partial<typeof state>) {
  state = { ...state, ...next };
  listeners.forEach((listener) => listener());
}

const ordered = () =>
  [...tracks]
    .filter((t) => t.element()?.isConnected)
    .toSorted((a, b) => (a.element()!.compareDocumentPosition(b.element()!) & Node.DOCUMENT_POSITION_FOLLOWING ? -1 : 1));

export const player = {
  subscribe: (listener: () => void) => {
    listeners.add(listener);
    return () => void listeners.delete(listener);
  },
  snapshot: () => state,
  add(track: Track) {
    tracks.add(track);
    return () => {
      tracks.delete(track);
      if (state.track === track) publish({ track: null });
    };
  },
  select(track: Track) {
    if (state.track !== track) state.track?.pause();
    track.setRate(state.speed);
    publish({ track });
  },
  step(by: 1 | -1) {
    const all = ordered();
    const next = all[(state.track ? all.indexOf(state.track) : -1) + by];
    if (!next) return;
    player.select(next);
    next.element()!.scrollIntoView({ block: 'nearest' });
    next.toggle();
  },
  nextSpeed: () => SPEEDS[(SPEEDS.indexOf(state.speed) + 1) % SPEEDS.length]!,
  setSpeed(speed: number) {
    state.track?.setRate(speed);
    publish({ speed });
  },
};
