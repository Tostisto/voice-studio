// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { browser, press, serve, type } from '@shared/testing';
import type { State } from './api';
import { App } from './App';

vi.mock('@shared/Sound', () => ({ Sound: ({ label }: { label: string }) => <span>Sound of {label}</span>, Level: () => null }));

const state: State = { engines: [{ id: 'nano', name: 'Nano', installed: true }], voices: [{ id: 'eva', speaker: 'Eva' }], rounds: [] };
let asked: ReturnType<typeof serve>;

beforeEach(() => {
  browser();
  asked = serve({ 'GET /api/state': () => state, 'POST /api/rounds': () => ({}) });
});

afterEach(cleanup);

it('asks for takes of the written text in the chosen voice', async () => {
  render(<App />);
  await screen.findByLabelText('Text to say');
  await type('Text to say', 'Dobré ráno.');
  await press('Generate');
  expect(asked.find(({ path }) => path === 'POST /api/rounds')?.body).toEqual({ voice: 'eva', engine: 'nano', language: 'cs', text: 'Dobré ráno.', count: 4 });
});

it('adds a voice in a dialog, which says itself what is missing and closes on Cancel', async () => {
  HTMLDialogElement.prototype.showModal = function () {
    this.open = true;
  };
  HTMLDialogElement.prototype.close = function () {
    this.open = false;
    this.dispatchEvent(new Event('close'));
  };
  render(<App />);
  await screen.findByLabelText('Text to say');
  await press('Add voice');
  const dialog = screen.getByRole('dialog', { name: 'Add a voice' });
  await act(async () => fireEvent.submit(dialog.querySelector('form')!));
  expect(within(dialog).getByRole('alert').textContent).toBe('Record or add a sample first.');

  await press('Cancel');
  expect(screen.queryByRole('dialog')).toBeNull();
  expect(screen.getByLabelText('Text to say')).toBeTruthy();
});
