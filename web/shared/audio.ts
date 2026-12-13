const HEADER_BYTES = 44;
const SAMPLE_BYTES = 2;

export const wavSeconds = (wav: Blob, rate: number) => (wav.size - HEADER_BYTES) / SAMPLE_BYTES / rate;

export function encodeWav(samples: Float32Array, rate: number): Blob {
  const dataBytes = samples.length * SAMPLE_BYTES;
  const view = new DataView(new ArrayBuffer(HEADER_BYTES + dataBytes));
  const text = (at: number, value: string) => new Uint8Array(view.buffer).set(new TextEncoder().encode(value), at);
  text(0, 'RIFF');
  view.setUint32(4, HEADER_BYTES - 8 + dataBytes, true);
  text(8, 'WAVEfmt ');
  view.setUint32(16, 16, true);
  view.setUint16(20, 1, true);
  view.setUint16(22, 1, true);
  view.setUint32(24, rate, true);
  view.setUint32(28, rate * SAMPLE_BYTES, true);
  view.setUint16(32, SAMPLE_BYTES, true);
  view.setUint16(34, SAMPLE_BYTES * 8, true);
  text(36, 'data');
  view.setUint32(40, dataBytes, true);
  samples.forEach((s, i) => view.setInt16(HEADER_BYTES + i * SAMPLE_BYTES, Math.max(-1, Math.min(1, s)) * 0x7fff, true));
  return new Blob([view], { type: 'audio/wav' });
}

export async function toWav(parts: Blob[], rate: number, check?: (seconds: number) => void): Promise<Blob> {
  const context = new AudioContext();
  let decoded: AudioBuffer[];
  try {
    decoded = await Promise.all(parts.map(async (blob) => context.decodeAudioData(await blob.arrayBuffer())));
  } finally {
    await context.close();
  }
  const seconds = decoded.reduce((sum, part) => sum + part.duration, 0);
  check?.(seconds);
  const offline = new OfflineAudioContext(1, Math.ceil(seconds * rate), rate);
  let start = 0;
  for (const part of decoded) {
    const source = offline.createBufferSource();
    source.buffer = part;
    source.connect(offline.destination);
    source.start(start);
    start += part.duration;
  }
  return encodeWav((await offline.startRendering()).getChannelData(0), rate);
}
