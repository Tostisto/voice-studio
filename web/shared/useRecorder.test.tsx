// @vitest-environment jsdom
import { act, renderHook } from '@testing-library/react';
import { expect, it, vi } from 'vitest';
import { useRecorder } from './useRecorder';

const nothing = () => undefined;

it('does not record over a take that is still being saved', async () => {
  const started = vi.fn<() => void>();
  vi.stubGlobal(
    'MediaRecorder',
    class {
      onstop = () => undefined;
      start = started;
      stop = () => this.onstop();
    },
  );
  vi.stubGlobal(
    'AudioContext',
    class {
      createAnalyser = () => ({ fftSize: 4, getFloatTimeDomainData: () => undefined });
      createMediaStreamSource = () => ({ connect: () => undefined });
      close = () => Promise.resolve();
    },
  );
  vi.stubGlobal('navigator', { mediaDevices: { getUserMedia: async () => ({ getTracks: () => [] }) } });
  let stored: () => void = nothing;
  const done = () => new Promise<void>((resolve) => (stored = resolve));
  const { result } = renderHook(() => useRecorder(done, nothing));
  const toggle = () => act(async () => result.current.toggle());

  await toggle();
  await toggle();
  expect(result.current.saving).toBe(true);
  await toggle();
  expect(started).toHaveBeenCalledTimes(1);

  await act(async () => stored());
  await toggle();
  expect(started).toHaveBeenCalledTimes(2);
});
