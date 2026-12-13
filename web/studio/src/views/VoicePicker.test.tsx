// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, beforeEach, expect, it, vi } from 'vitest';
import { api, type Download, type Settings, type Voice } from '../api';
import { VoicePicker } from './VoicePicker';

const settings: Settings = { voice: 'eva', speed: 1, pause: 0.25, pronunciations: {}, parameters: {} };
const voice: Voice = {
  id: 'eva',
  displayName: 'Eva',
  engine: 'piper',
  language: 'cs',
  trained: false,
  license: '',
  credit: null,
  parameters: null,
  adjustableSpeed: true,
};
const jirka: Download = { id: 'jirka', name: 'Jirka', languages: ['cs'], megabytes: 60, license: 'MIT', state: 'available', percent: 0 };

const refresh = vi.fn<() => void>();

beforeEach(async () => {
  HTMLDialogElement.prototype.showModal = function () {
    this.open = true;
  };
  URL.createObjectURL = () => 'blob:sample';
  URL.revokeObjectURL = () => undefined;
  vi.spyOn(api, 'downloads').mockResolvedValue([jirka]);
  render(<VoicePicker voices={[voice]} refresh={refresh} settings={settings} choose={() => undefined} />);
  await act(async () => fireEvent.click(screen.getByRole('button')));
});

afterEach(cleanup);

const press = (name: string) => act(async () => fireEvent.click(screen.getByRole('button', { name })));

it('says why a download did not start, in the words of the server', async () => {
  vi.spyOn(api, 'download').mockRejectedValue(new Error('The disk is full.'));
  await press('Download Jirka');
  expect(screen.getByText('The disk is full.')).toBeTruthy();
});

it('offers to play again when the browser could not play a sample', async () => {
  vi.spyOn(api, 'speech').mockResolvedValue(new Blob());
  vi.spyOn(HTMLMediaElement.prototype, 'pause').mockReturnValue();
  vi.spyOn(HTMLMediaElement.prototype, 'play').mockRejectedValue(new Error('No sound device.'));
  await press('Play Eva');
  expect(screen.getByText('No sound device.')).toBeTruthy();
  expect(screen.getByRole('button', { name: 'Play Eva' })).toBeTruthy();
});

it('shows a downloaded voice at once, though another is still on its way', async () => {
  const kasandra: Download = { ...jirka, id: 'kasandra', name: 'Kasandra', state: 'downloading' };
  vi.spyOn(api, 'download').mockResolvedValue(undefined);
  vi.spyOn(api, 'downloads').mockResolvedValue([{ ...jirka, state: 'installed' }, kasandra]);
  refresh.mockClear();
  await press('Download Jirka');
  expect(refresh).toHaveBeenCalled();
});
