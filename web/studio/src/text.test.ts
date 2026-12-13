import { expect, it } from 'vitest';
import { byPreference, looksCzech, nameFor, textOf, voiceGroups } from './text';

it('reads only the spoken text of a subtitle file', () => {
  const srt = '1\r\n00:00:00,000 --> 00:00:01,000\r\n<i>Ahoj.</i>\r\n\r\n2\r\n00:00:01,000 --> 00:00:02,000\r\nJak se\r\nmáš?\r\n';
  expect(textOf('a.SRT', srt)).toBe('Ahoj.\nJak se máš?');
  expect(textOf('a.txt', ' 1 --> 2 ')).toBe('1 --> 2');
});

it('lists the favourite voices first', () => {
  expect(byPreference([{ id: 'b' }, { id: 'supertonic-10' }, { id: 'supertonic-3' }]).map((v) => v.id)).toEqual(['supertonic-3', 'supertonic-10', 'b']);
});

it('lists your own voices first and leaves out empty groups', () => {
  const ready = { engine: 'piper', trained: false };
  const mine = { engine: 'piper', trained: true };
  const clone = { engine: 'clone', trained: false };
  expect(voiceGroups([ready, clone, mine]).map((g) => [g.title, g.voices])).toEqual([
    ['Trained by you', [mine]],
    ['Cloned', [clone]],
    ['Ready-made', [ready]],
  ]);
  expect(voiceGroups([ready])).toHaveLength(1);
});

it('names a script after its first words', () => {
  expect(nameFor('  Dobrý den.\nDalší řádek.')).toBe('Dobrý den.');
  expect(nameFor('Dobrý den. Vstupenka stojí 250 Kč a sleva je 15 %.')).toBe('Dobrý den. Vstupenka stojí 250 Kč');
  expect(nameFor('a'.repeat(60))).toHaveLength(40);
});

it('knows Czech by letters other languages do not use', () => {
  expect(looksCzech('Umírám hlady, příteli.')).toBe(true);
  expect(looksCzech('Olá, tudo bem? Señor, š.')).toBe(false);
});
