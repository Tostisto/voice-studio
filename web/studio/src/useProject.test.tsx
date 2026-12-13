// @vitest-environment jsdom
import { act, renderHook } from '@testing-library/react';
import { beforeEach, expect, it, vi } from 'vitest';
import { api, type Project, type SaveRequest, type Settings } from './api';
import { useProject } from './useProject';

const settings: Settings = { voice: 'a', speed: 1, pause: 0.25, pronunciations: {}, parameters: {} };
const segment = (id: string, text: string) => ({ id, text, ready: false, version: null, voice: null });
const project = (id: string): Project => ({ ...settings, id, name: id, segments: [segment('s1', 'Jedna.')] });

let kept: Project;
let saved: { url: string; body: SaveRequest }[] = [];
let taken: string[] = [];

beforeEach(() => {
  kept = project('p');
  saved = [];
  taken = [];
  vi.spyOn(api, 'save').mockImplementation(async (id, body) => {
    saved.push({ url: id, body });
    const segments = body.segments.map((s, i) => segment(s.id ?? `new${i}`, s.text));
    return (kept = { ...project(id), segments });
  });
  vi.spyOn(api, 'project').mockImplementation(async () => kept);
  vi.spyOn(api, 'take').mockImplementation(async (id, part) => {
    taken.push(`${id}/${part}`);
    return kept;
  });
});

const open = (id = 'p') => renderHook(() => useProject(project(id), settings, 0, vi.fn()));

it('leaves an empty new sentence out, then keeps the id the server gave it', async () => {
  const { result } = open();
  act(() => result.current.add(0));
  await act(() => result.current.save());
  expect(saved[0]!.body.segments).toHaveLength(1);

  const key = result.current.drafts[1]!.key;
  act(() => result.current.edit(key, { text: 'Dva.', voice: 'b' }));
  await act(() => result.current.save());
  await act(() => result.current.save());

  expect(saved[1]!.body.segments[1]).toEqual({ id: undefined, text: 'Dva.', voice: 'b' });
  expect(saved[2]!.body.segments[1]!.id).toBe('new1');
  expect(result.current.idOf(key)).toBe('new1');
});

it('saves a new order, and takes from the project it was started in', async () => {
  const first = open('first');
  act(() => first.result.current.add(0));
  act(() => first.result.current.edit(first.result.current.drafts[1]!.key, { text: 'Dva.' }));
  await act(() => first.result.current.save());
  await act(async () => first.result.current.move(1, 0));
  expect(saved.at(-1)!.body.segments.map((s) => s.text)).toEqual(['Dva.', 'Jedna.']);

  const take = first.result.current.take('s1');
  first.unmount();
  open('second');
  await act(() => take);
  expect(taken).toEqual(['first/s1']);
});

it('refuses to generate a sentence with no text', async () => {
  const { result } = open();
  act(() => result.current.add(0));
  await expect(act(() => result.current.take(result.current.drafts[1]!.key))).rejects.toThrow('Write the sentence first.');
  expect(taken).toEqual([]);
});

it('knows a sentence was removed, also from a render before the removal', () => {
  const { result } = open();
  const before = result.current;
  act(() => before.add(0));
  const key = result.current.drafts[1]!.key;
  expect(before.has(key)).toBe(true);
  act(() => result.current.remove(key));
  expect(before.has(key)).toBe(false);
});

it('saves the rest while a sentence or the name is cleared', async () => {
  const { result } = open();
  act(() => result.current.add(0));
  act(() => result.current.edit(result.current.drafts[1]!.key, { text: 'Dva.' }));
  act(() => {
    result.current.edit('s1', { text: ' ' });
    result.current.setName('');
  });
  await act(() => result.current.save());
  expect(saved[0]!.body.name).toBe('p');
  expect(saved[0]!.body.segments.map((s) => s.text)).toEqual(['Jedna.', 'Dva.']);
  await expect(act(() => result.current.take('s1'))).rejects.toThrow('Write the sentence first.');
});

it('takes over what an agent changed, but never what the person is changing', async () => {
  kept = { ...project('p'), segments: [segment('s1', 'Jedna.'), segment('s2', 'Dva.')] };
  const { result } = renderHook(() => useProject(kept, settings, 0, vi.fn()));
  kept = { ...kept, segments: [segment('s1', 'Jedna od agenta.'), segment('s2', 'Dva od agenta.')] };
  act(() => result.current.edit('s2', { text: 'Dva ode mě.' }));

  await act(() => result.current.save());

  expect(saved[0]!.body.segments.map((s) => s.text)).toEqual(['Jedna od agenta.', 'Dva ode mě.']);
  expect(result.current.drafts.map((d) => d.text)).toEqual(['Jedna od agenta.', 'Dva ode mě.']);
});

it('shows a change made elsewhere without saving anything', async () => {
  const { result } = open();
  kept = { ...kept, segments: [{ ...segment('s1', 'Jedna od agenta.'), ready: true }] };

  await act(async () => result.current.sync());

  expect(result.current.drafts[0]!.text).toBe('Jedna od agenta.');
  expect(result.current.segment(result.current.drafts[0]!)?.ready).toBe(true);
  expect(saved).toEqual([]);
});
