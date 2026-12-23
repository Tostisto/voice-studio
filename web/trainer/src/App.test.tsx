// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { browser, press, serve, type } from '@shared/testing';
import type { Model, Script, State } from './api';
import { App } from './App';
import { NORMAL } from './logic';

vi.mock('@shared/Sound', () => ({ Sound: ({ label }: { label: string }) => <span>Sound of {label}</span>, Level: () => null }));

const sentences = Array.from({ length: 25 }, (_, index) => `Věta číslo ${index + 1}.`);
const script: Script = {
  language: 'cs',
  id: 'eva',
  stamp: 'one',
  speaker: 'Eva',
  sentences,
  recorded: sentences.map((_, index) => index),
  lengths: {},
  seconds: 4000,
  previous: [],
  epochs: null,
  failed: false,
  complete: false,
  options: null,
  history: [],
  checkpoint: false,
  import: null,
};
const model = (id: string): Model => ({ id, bytes: 1, license: '', credit: '', trained: false, variety: 0.6, rhythm: 0.8, pronunciations: {} });
const languages = [
  { id: 'cs', label: 'Czech', missing: '' },
  { id: 'en', label: 'English', missing: 'run setup.sh en first' },
];
const training = { running: false, name: null, epoch: null, seconds: null, remaining: null, target: null, failed: false, log: '' };
const state: State = { languages, models: [model('jirka'), model('kasandra')], rounds: [], datasets: [script], training };
const others = Array.from({ length: 30 }, (_, index) => ({ id: `other${index}`, name: `Other ${index}`, language: 'cs' }));
const english = [1, 2].map((number) => ({ id: `english${number}`, name: `English ${number}`, language: 'en' }));
let asked: ReturnType<typeof serve>;

beforeEach(() => {
  browser();
  asked = serve({
    'GET /api/state': (_, url) => (url.searchParams.get('known') === 'one' ? { ...state, datasets: [{ id: 'eva', stamp: 'one' }] } : state),
    'POST /api/train/start': () => ({}),
    'GET /api/listening': () => ({ test: null }),
    'GET /api/listening/voices': () => ({
      voices: [{ id: 'jirka', name: 'Jirka', language: 'cs' }, { id: 'kasandra', name: 'Kasandra', language: 'cs' }, ...others, ...english],
    }),
    'POST /api/listening/start': () => ({}),
    'POST /api/datasets': () => ({}),
  });
});

afterEach(cleanup);

it('finds a sentence among many, by its words or its number', async () => {
  render(<App />);
  await type(await screen.findByLabelText(/Find a sentence/).then((field) => field.getAttribute('aria-label')!), 'číslo 13');
  expect(screen.getByText('Věta číslo 13.')).toBeTruthy();
  expect(screen.queryByText('Věta číslo 14.')).toBeNull();
});

it('starts a training, and keeps the sentences the server did not send again', async () => {
  render(<App />);
  await screen.findByLabelText(/Find a sentence/);
  await act(async () => fireEvent.click(screen.getByLabelText('Training')));
  await press('Start training');
  expect(asked.find(({ path }) => path === 'POST /api/train/start')?.body).toMatchObject({ name: 'eva', epochs: 1000 });
  expect(asked.at(-1)!.path).toBe('GET /api/state?known=one');
  expect(screen.getByText(/of audio from 25 sentences/)).toBeTruthy();
});

it('offers a blind test of the installed voices that can start at once', async () => {
  render(<App />);
  await screen.findByLabelText(/Find a sentence/);
  await press('Compare them blind');
  await screen.findByLabelText('Jirka');
  await press('Prepare the test');
  expect(asked.find(({ path }) => path === 'POST /api/listening/start')?.body).toMatchObject({ voices: ['jirka', 'kasandra'] });
});

it('never starts from a voice that was deleted meanwhile', async () => {
  sessionStorage.setItem('training eva', JSON.stringify({ ...NORMAL, base: 'gone' }));
  render(<App />);
  await screen.findByLabelText(/Find a sentence/);
  await act(async () => fireEvent.click(screen.getByLabelText('Training')));
  await press('Start training');
  expect(asked.find(({ path }) => path === 'POST /api/train/start')?.body).not.toMatchObject({ base: 'gone' });
  expect(JSON.stringify(asked)).not.toContain('gone');
});

it('creates a voice in the chosen language, and says what its training needs', async () => {
  render(<App />);
  await screen.findByLabelText(/Find a sentence/);
  await press('New voice');
  const words = screen.getByLabelText(/What they will read/);
  expect(words.lang).toBe('cs');
  expect(screen.queryByText(/setup.sh/)).toBeNull();

  await type('Language', 'en');
  expect(words.lang).toBe('en');
  expect(screen.getByText('You can record now. Before training, run setup.sh en first.')).toBeTruthy();
  await press('Use the starter script');
  expect(asked.at(-1)!.path).toBe('GET /starter.en.txt');

  await type(/Short name/, 'eve');
  await type('Who is speaking?', 'Eve');
  await act(async () => fireEvent.submit(words.closest('form')!));
  expect(asked.find(({ path }) => path === 'POST /api/datasets')?.body).toMatchObject({ name: 'eve', language: 'en' });
});

it('does not start a training whose language is not set up', async () => {
  state.datasets = [{ ...script, stamp: 'two', language: 'en' }];
  render(<App />);
  await screen.findByLabelText(/Find a sentence/);
  await act(async () => fireEvent.click(screen.getByLabelText('Training')));
  expect(screen.getByText('Training in English is not set up on this computer')).toBeTruthy();
  expect(screen.getByText('Run setup.sh en first.')).toBeTruthy();
  expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Start training' }).disabled).toBe(true);
  expect(screen.getByRole('option', { name: 'The stock English voice' })).toBeTruthy();
  state.datasets = [script];
});

it('compares voices of one language with sentences in it', async () => {
  render(<App />);
  await screen.findByLabelText(/Find a sentence/);
  await press('Compare them blind');
  await screen.findByLabelText('Jirka');
  await type('Language', 'en');
  expect(screen.queryByLabelText('Jirka')).toBeNull();
  await act(async () => fireEvent.click(screen.getByLabelText('English 1')));
  await act(async () => fireEvent.click(screen.getByLabelText('English 2')));
  await press('Prepare the test');
  const body = asked.find(({ path }) => path === 'POST /api/listening/start')?.body as { voices: string[]; sentences: string };
  expect(body.voices).toEqual(['english1', 'english2']);
  expect(body.sentences).toMatch(/^Hello/);
});
