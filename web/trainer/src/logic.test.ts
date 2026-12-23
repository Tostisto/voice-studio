import { describe, expect, it } from 'vitest';
import type { Round } from './api';
import {
  clipFile,
  linesOf,
  removedOf,
  nextTodo,
  outcome,
  heardIn,
  microphoneAdvice,
  modelName,
  rareSounds,
  roughly,
  snapshotClock,
  newStage,
  settingsOf,
  checkLength,
  oldSnapshots,
  changed,
  NORMAL,
  summaryOf,
  withCurrent,
} from './logic';

describe('a script', () => {
  const script = { sentences: ['a', 'b', 'c', '', 'e'], recorded: [0, 2], removed: [1, 3] };

  it('shows what was not removed, and offers back what was', () => {
    expect(linesOf(script).map((line) => line.text)).toEqual(['a', 'c', 'e']);
    expect(removedOf(script)).toEqual([{ index: 1, text: 'b' }]);
  });

  it('finds the next sentence without a recording and wraps around', () => {
    expect(nextTodo(script)).toBe(4);
    expect(nextTodo({ sentences: ['a', 'b'], recorded: [1] }, 1)).toBe(0);
    expect(nextTodo({ sentences: ['a'], recorded: [0] })).toBeNull();
  });
});

it('tells what the recogniser heard from other problems of a take', () => {
  expect(heardIn(['too quiet', 'check the words, the recogniser heard: Dobrý den.'])).toBe('Dobrý den.');
  expect(heardIn(['too quiet'])).toBeUndefined();
});

it('says what is wrong with a saved recording', () => {
  expect(outcome('Saved', [])).toBe('Saved.');
  expect(outcome('Kept', ['too quiet', 'clipped'])).toBe('Kept, but it is too quiet and clipped.');
});

it('names clips as the server does', () => {
  expect(clipFile(7)).toBe('s0007.wav');
});

it('counts ch as one sound and lists what a script barely holds', () => {
  const rare = rareSounds(['chata chata chata chata chata'], 'cs');
  expect(rare).not.toContain('ch');
  expect(rare).toContain('c');
  expect(rare).toContain('ř');
});

it('looks for the sounds of the language the script is in', () => {
  const rare = rareSounds(['the thing is with them, both think'], 'en');
  expect(rare).not.toContain('th');
  expect(rare).not.toContain('ř');
  expect(rareSounds(['etwas'], 'de')).toEqual([]);
});

it('names a trained voice without its language and quality', () => {
  expect(modelName({ id: 'cs_CZ-eva-medium', trained: true })).toBe('eva');
  expect(modelName({ id: 'en_US-eve-medium', trained: true })).toBe('eve');
});

const steady = (count: number, level: number) => Array.from({ length: count }, () => level);

it('judges a microphone test by its noise floor and loudest point', () => {
  const quietRoom = [...steady(30, 0.05), ...steady(30, 0.85)];
  expect(microphoneAdvice(quietRoom)).toEqual([]);
  expect(microphoneAdvice(steady(60, 0.5))[0]).toMatch(/Too quiet/);
  expect(microphoneAdvice([...steady(30, 0.6), ...steady(30, 0.85)])[0]).toMatch(/noisy/);
  expect(microphoneAdvice(quietRoom.slice(0, 39))).toEqual(['Record at least two seconds.']);
});

it('rounds long waits', () => {
  expect(roughly(7800)).toBe('about 2 h 10 min');
  expect(roughly(20)).toBe('about 1 min');
});

it('times automatic snapshots from the start of a run that has a checkpoint', () => {
  const hour = 3_600_000;
  const running = { running: true, epoch: 1 };
  expect(snapshotClock(0, hour, { running: false, epoch: 1 }, 15)).toEqual({ since: hour, due: false });
  expect(snapshotClock(0, hour, { running: true, epoch: null }, 15)).toEqual({ since: hour, due: false });
  expect(snapshotClock(hour, hour + 3000, running, 15)).toEqual({ since: hour, due: false });
  expect(snapshotClock(0, hour, running, 15)).toEqual({ since: hour, due: true });
  expect(snapshotClock(0, hour, running, 0)).toEqual({ since: hour, due: false });
});

describe('newStage', () => {
  it('is only for what a resumed checkpoint would overrule', () => {
    const kept = settingsOf({ epochs: 200, options: null });

    expect(newStage(kept, { ...kept, batchSize: 8, precision: 'full' })).toBe(false);
    expect(newStage(kept, { ...kept, learningRate: 0.0001 })).toBe(true);
  });
});

it('sends a long file to the import, which can cut it', () => {
  expect(() => checkLength(30)).not.toThrow();
  expect(() => checkLength(95)).toThrow('1:35');
});

const round = (id: string, more: Partial<Round> = {}): Round => ({ id, voice: 'a', text: id, status: 'done', message: '', samples: [], ...more });

it('never offers to delete the newest snapshot, the one in Studio or the stock voice', () => {
  const rounds = [
    round('running', { status: 'running' }),
    round('failed', { status: 'failed' }),
    round('newest'),
    round('used', { installed: 'x' }),
    round('old'),
    round('stock', { baseline: true }),
  ];
  expect(oldSnapshots(rounds).map((r) => r.id)).toEqual(['failed', 'old']);
});

describe('training settings', () => {
  it('are summed up in one line', () => {
    expect(summaryOf(NORMAL)).toBe('1000 epochs, small model');
    expect(summaryOf({ ...NORMAL, epochs: 200, melWeight: 60, precision: 'full' })).toBe('200 epochs, full precision, own learning settings');
  });

  it('can go back to normal only when something differs, and the starting voice does not count', () => {
    expect(changed({ ...NORMAL, base: 'anna' })).toBe(false);
    expect(changed({ ...NORMAL, epochs: 200 })).toBe(true);
  });

  it('show a value that is not among the offered ones', () => {
    const offered = [{ id: 200, label: 'Short' }];
    expect(withCurrent(offered, 200, 'Your own')).toEqual(offered);
    expect(withCurrent(offered, 350, 'Your own').at(-1)).toEqual({ id: 350, label: 'Your own' });
  });
});
