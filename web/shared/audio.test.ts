import { expect, it } from 'vitest';
import { encodeWav } from './audio';

it('writes a 16-bit mono WAV of the right length', async () => {
  const bytes = new DataView(await encodeWav(new Float32Array([0, 1, -1]), 22050).arrayBuffer());
  expect(bytes.byteLength).toBe(50);
  expect(bytes.getUint32(24, true)).toBe(22050);
  expect(bytes.getInt16(46, true)).toBe(32767);
});
