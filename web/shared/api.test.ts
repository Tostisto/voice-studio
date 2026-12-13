import { afterEach, expect, it, vi } from 'vitest';
import { api } from './api';

const answer = (body: string, status: number) => vi.stubGlobal('fetch', () => Promise.resolve(new Response(body, { status })));

afterEach(() => vi.unstubAllGlobals());

it('passes on what the server says is wrong', async () => {
  answer('{"error":"No such voice."}', 400);
  await expect(api('/api/state')).rejects.toThrow('No such voice.');
});

it('says so when the answer does not come from the server itself', async () => {
  answer('<html>Bad gateway</html>', 502);
  await expect(api('/api/state')).rejects.toThrow('The server answered 502.');
});
