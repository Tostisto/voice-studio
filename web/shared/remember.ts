import { useCallback, useEffect, useRef, useState } from 'react';

export function read<T>(store: Storage, key: string): T | undefined {
  try {
    return (JSON.parse(store.getItem(key) ?? 'null') as T | null) ?? undefined;
  } catch {
    return undefined;
  }
}

export function write(store: Storage, key: string, value: unknown) {
  try {
    store.setItem(key, JSON.stringify(value));
  } catch {
    return;
  }
}

export function useRemembered<T>(key: string, initial: T | (() => T), store: Storage = localStorage) {
  const [value, setValue] = useState<T>(() => read<T>(store, key) ?? (typeof initial === 'function' ? (initial as () => T)() : initial));
  useEffect(() => write(store, key, value), [store, key, value]);
  return [value, setValue] as const;
}

type Place = Record<string, string>;
const PLACE = 'place';

export function placeOf<T extends Place>(home: T, query: string, last: unknown): T {
  const asked = Object.fromEntries(new URLSearchParams(query));
  const from = { ...((last ?? {}) as Place), ...asked };
  return Object.fromEntries(Object.entries(home).map(([part, usual]) => [part, typeof from[part] === 'string' ? from[part] : usual])) as T;
}

export function usePlace<T extends Place>(home: T) {
  const start = useRef(home);
  const [place, setPlace] = useState(() => placeOf(home, location.search, read(localStorage, PLACE)));
  const now = useRef(place);

  const show = useCallback((next: T) => {
    now.current = next;
    write(localStorage, PLACE, next);
    setPlace(next);
  }, []);
  useEffect(() => {
    history.replaceState(null, '', address(now.current));
    const back = () => show(placeOf(start.current, location.search, undefined));
    window.addEventListener('popstate', back);
    return () => window.removeEventListener('popstate', back);
  }, [show]);

  const go = useCallback(
    (change: Partial<T>) => {
      const next = { ...now.current, ...change };
      if (address(next) === address(now.current)) return;
      history.pushState(null, '', address(next));
      show(next);
    },
    [show],
  );
  return [place, go] as const;
}

const address = (place: Place) => `?${new URLSearchParams(Object.entries(place).filter(([, value]) => value))}`;
