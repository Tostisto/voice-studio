import { expect, it, vi } from 'vitest';
import { player, type Track } from './player';

const track = (): Track => ({
  element: () => null,
  toggle: vi.fn<Track['toggle']>(),
  pause: vi.fn<Track['pause']>(),
  skip: vi.fn<Track['skip']>(),
  setRate: vi.fn<Track['setRate']>(),
  rate: vi.fn<Track['rate']>(),
});

it('plays one take at a time, at the chosen speed, and forgets a removed one', () => {
  const [first, second] = [track(), track()];
  player.add(first);
  const removeSecond = player.add(second);
  player.select(first);
  player.setSpeed(1.5);
  player.select(second);

  expect(first.pause).toHaveBeenCalled();
  expect(second.setRate).toHaveBeenLastCalledWith(1.5);
  removeSecond();
  expect(player.snapshot().track).toBeNull();
});
