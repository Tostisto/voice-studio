import { expect, it } from 'vitest';
import { badRespellings, parseRespellings, respellingLines } from './respellings';

it('reads respellings, drops unusable lines and shows the rest the way they are typed', () => {
  const entries = parseRespellings('ChatGPT = čet džípítí\nbad line\n a= \nWi = vaj');
  expect(entries).toEqual({ ChatGPT: 'čet džípítí', Wi: 'vaj' });
  expect(respellingLines(entries)).toBe('ChatGPT = čet džípítí\nWi = vaj');
});

it('names the lines that would be lost', () => {
  expect(badRespellings('a = b\n\nbroken\nc =')).toEqual(['broken', 'c =']);
});
