import { describe, expect, it } from 'vitest';
import { placeOf } from './remember';

const home = { view: 'record', script: '' };

describe('placeOf', () => {
  it('goes where the address says, and keeps the rest as it was', () => {
    expect(placeOf(home, '?view=train', { view: 'models', script: 'anna' })).toEqual({ view: 'train', script: 'anna' });
  });

  it('returns to the last place when the address names none', () => {
    expect(placeOf(home, '', { view: 'train', script: 'anna' })).toEqual({ view: 'train', script: 'anna' });
    expect(placeOf(home, '?utm=x', { view: 'train' })).toEqual({ view: 'train', script: '' });
  });

  it('starts at home when what was kept makes no sense', () => {
    expect(placeOf(home, '', null)).toEqual(home);
    expect(placeOf(home, '', { view: 3, other: 'x' })).toEqual(home);
  });
});
