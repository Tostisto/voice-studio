import { MoonIcon, SunIcon } from '@phosphor-icons/react';
import { useSyncExternalStore } from 'react';
import { Button } from './controls';

const KEY = 'color-scheme';
const system = () => window.matchMedia('(prefers-color-scheme: dark)');
const meta = () => document.querySelector<HTMLMetaElement>('meta[name="color-scheme"]');
const listeners = new Set<() => void>();

type Scheme = 'light' | 'dark';

function current(): Scheme {
  const chosen = meta()?.content;
  if (chosen === 'light' || chosen === 'dark') return chosen;
  return system().matches ? 'dark' : 'light';
}

function subscribe(listener: () => void) {
  const media = system();
  media.addEventListener('change', listener);
  listeners.add(listener);
  return () => {
    media.removeEventListener('change', listener);
    listeners.delete(listener);
  };
}

export const useScheme = () => useSyncExternalStore(subscribe, current);

function toggle() {
  const next: Scheme = current() === 'dark' ? 'light' : 'dark';
  const follow = next === (system().matches ? 'dark' : 'light');
  meta()!.content = follow ? 'light dark' : next;
  try {
    if (follow) localStorage.removeItem(KEY);
    else localStorage.setItem(KEY, next);
  } catch (error) {
    console.warn(error);
  }
  listeners.forEach((listener) => listener());
}

export function colour(token: string) {
  const probe = document.body.appendChild(document.createElement('i'));
  probe.style.color = `var(${token})`;
  const value = getComputedStyle(probe).color;
  probe.remove();
  return value;
}

export function ThemeToggle() {
  const scheme = useScheme();
  const label = scheme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme';
  return (
    <Button quiet aria-label={label} onClick={toggle}>
      {scheme === 'dark' ? <SunIcon aria-hidden /> : <MoonIcon aria-hidden />}
    </Button>
  );
}
