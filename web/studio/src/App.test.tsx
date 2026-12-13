// @vitest-environment jsdom
import { cleanup, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { browser, press, serve, type } from '@shared/testing';
import type { Project, SaveRequest, Voice } from './api';
import { App } from './App';

vi.mock('@shared/Sound', () => ({ Sound: ({ label }: { label: string }) => <span>Sound of {label}</span>, Level: () => null }));

const voice = (id: string, language: string, adjustableSpeed = true): Voice => ({
  id,
  displayName: id,
  engine: adjustableSpeed ? 'piper' : 'clone',
  language,
  trained: false,
  license: 'MIT',
  credit: null,
  parameters: null,
  adjustableSpeed,
});

let voices: Voice[];
let stored: Project;
let asked: ReturnType<typeof serve>;

beforeEach(() => {
  browser();
  voices = [voice('Eva', 'cs')];
  asked = serve({
    'GET /api/voices': () => voices,
    'GET /api/projects': () => [],
    'POST /api/projects': (body) => {
      const { text, ...settings } = body as Project & { text: string };
      const segments = text.split('\n').map((line, index) => ({ id: `s${index}`, text: line, ready: false, version: null, voice: null }));
      return (stored = { ...settings, id: 'p', segments });
    },
    'GET /api/projects/p': () => stored,
    'PUT /api/projects/p': (body) => {
      const sent = body as SaveRequest;
      const segments = sent.segments.map((s, index) => {
        const old = stored.segments.find((o) => o.id === s.id);
        const same = old?.text === s.text;
        return { id: s.id ?? `new${index}`, text: s.text, voice: s.voice ?? null, ready: same && old.ready, version: old?.version ?? null };
      });
      return (stored = { ...stored, ...sent, segments });
    },
    'POST /api/projects/p/segments/s0/take': () => made('s0'),
    'POST /api/projects/p/segments/s1/take': () => made('s1'),
    'GET /api/projects/p/audio': () => ({}),
  });
});

afterEach(cleanup);

const made = (id: string) => (stored = { ...stored, segments: stored.segments.map((s) => (s.id === id ? { ...s, ready: true, version: 'v1' } : s)) });

const takes = () => asked.filter(({ path }) => path.endsWith('/take')).map(({ path }) => path);

it('makes a voiceover sentence by sentence, and only a changed sentence is made again', async () => {
  render(<App />);
  await screen.findByLabelText('Text to read');
  await type('Text to read', 'První věta.\nDruhá věta.');
  await press('Edit sentence by sentence');
  expect(screen.getByText('0 of 2 ready')).toBeTruthy();

  await press('Make the voiceover');
  expect(await screen.findByText('Sound of the voiceover')).toBeTruthy();
  expect(screen.getByText('2 of 2 ready')).toBeTruthy();
  expect(screen.queryByRole('button', { name: 'Generate missing' })).toBeNull();
  expect(takes()).toHaveLength(2);

  await type('Sentence 2', 'Jiná věta.');
  expect(screen.queryByText('Sound of the voiceover')).toBeNull();
  await press('Make the voiceover');
  await screen.findByText('Sound of the voiceover');
  expect(takes()).toEqual(['s0', 's1', 's1'].map((id) => `POST /api/projects/p/segments/${id}/take`));
});

it('warns when the voice speaks another language, and hides a speed the voice ignores', async () => {
  voices = [voice('Anna', 'en', false)];
  render(<App />);
  await screen.findByLabelText('Text to read');
  await type('Text to read', 'Příliš žluťoučký kůň.');
  expect(screen.getByText(/looks Czech, but the voice speaks English/)).toBeTruthy();
  expect(screen.queryByLabelText(/^Speed/)).toBeNull();
});
