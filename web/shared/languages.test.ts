import { expect, it } from 'vitest';
import { codeOf, languageName, languagesOf } from './languages';
import { phrasesIn } from './phrases';
import { voiceName } from './voices';

it('lists each language once, Czech and English first', () => {
  expect(languagesOf(['de-DE', 'en-US', 'da', 'en-GB', 'cs-CZ']).map((l) => l.label)).toEqual(['Czech', 'English', 'Danish', 'German']);
  expect(languageName('en-GB')).toBe('English');
  expect(codeOf('en_US-eve-medium')).toBe('en');
});

it('has test phrases for the languages it knows', () => {
  expect(phrasesIn('en-GB')[0]!.id).toMatch(/^Hello/);
  expect(phrasesIn('fi')).toEqual([]);
});

it('calls a downloaded voice by its name and leaves the others as they are', () => {
  expect(voiceName('cs_CZ-jirka-medium')).toBe('Jirka');
  expect(voiceName('en_US-kristin-medium')).toBe('Kristin');
  expect(voiceName('eva (cloned voice)')).toBe('eva');
  expect(voiceName('ss (v1)')).toBe('ss (v1)');
  expect(voiceName('odd')).toBe('odd');
});
