import { expect, it } from 'vitest';
import { duration, inOrder, level, messageOf, timecode } from './format';

it('writes times as minutes and seconds', () => {
  expect(duration(75.4)).toBe('1:15');
  expect(duration(125.4)).toBe('2:05');
  expect(timecode(65.27)).toBe('1:05.2');
});

it('puts silence at the bottom of the meter and full scale at the top', () => {
  expect(level(new Float32Array(4))).toBe(0);
  expect(level(new Float32Array([0, -1]))).toBe(1);
});

it('puts files in the order of the numbers in their names', () => {
  const names = inOrder([{ name: 'věta 10.wav' }, { name: 'věta 2.wav' }, { name: 'úvod.wav' }]).map((f) => f.name);
  expect(names).toEqual(['úvod.wav', 'věta 2.wav', 'věta 10.wav']);
});

it('shows a message of the server as whole sentences', () => {
  expect(messageOf(new Error('the lab is busy. Try again later'))).toBe('The lab is busy. Try again later.');
  expect(messageOf(new Error('The disk is full.'))).toBe('The disk is full.');
});
