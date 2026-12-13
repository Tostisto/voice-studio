// @vitest-environment jsdom
import { act, cleanup, renderHook } from '@testing-library/react';
import { afterEach, expect, it, vi } from 'vitest';
import { serve } from './testing';
import { useServer } from './useServer';

const isBusy = () => false;

afterEach(cleanup);

it('finishes an action whose reload failed, and says the server is lost until it answers', async () => {
  let gone = false;
  serve({
    'GET /api/state': () => {
      if (gone) throw new Error('No connection');
      return {};
    },
  });
  const { result } = renderHook(() => useServer(isBusy));
  await act(async () => undefined);
  const after = vi.fn<() => void>();

  gone = true;
  await act(async () => result.current.act(async () => undefined, after));

  expect(after).toHaveBeenCalledTimes(1);
  expect(result.current.notice).toEqual({ text: 'No connection.', bad: true });

  gone = false;
  await act(async () => result.current.refresh());
  expect(result.current.notice).toBeNull();
});
