import { useCallback, useEffect, useRef, useState } from 'react';
import type { Fail } from '@shared/actions';
import { toWav, wavSeconds } from '@shared/audio';
import { inOrder } from '@shared/format';

export const SHORTEST = 3;
export const LONGEST = 60;

const RATE = 48000;

export interface Part {
  id: number;
  name: string;
  audio: Blob;
  seconds: number;
}

export function useSample(fail: Fail) {
  const [parts, setParts] = useState<Part[]>([]);
  const [sample, setSample] = useState<{ audio: Blob; url: string } | null>(null);
  const [reading, setReading] = useState(0);
  const count = useRef(0);

  const add = useCallback(
    async (files: { name: string; audio: Blob }[]) => {
      setReading((n) => n + 1);
      const refused: string[] = [];
      for (const { name, audio } of inOrder(files)) {
        try {
          const wav = await toWav([audio], RATE);
          const part = { id: ++count.current, name, audio: wav, seconds: wavSeconds(wav, RATE) };
          setParts((all) => [...all, part]);
        } catch {
          refused.push(name);
        }
      }
      setReading((n) => n - 1);
      if (refused.length) fail(new Error(`This browser cannot read ${refused.join(', ')}. Use WAV, MP3, M4A or FLAC.`));
    },
    [fail],
  );

  const remove = (id: number) => setParts((all) => all.filter((part) => part.id !== id));

  useEffect(() => {
    if (!parts.length) return;
    let wanted = true;
    let url = '';
    const joined =
      parts.length === 1
        ? Promise.resolve(parts[0]!.audio)
        : toWav(
            parts.map((part) => part.audio),
            RATE,
          );
    joined.then((audio) => {
      if (!wanted) return;
      url = URL.createObjectURL(audio);
      setSample({ audio, url });
    }, fail);
    return () => {
      wanted = false;
      URL.revokeObjectURL(url);
      setSample(null);
    };
  }, [parts, fail]);

  return { parts, sample, reading: reading > 0, add, remove, seconds: parts.reduce((sum, part) => sum + part.seconds, 0) };
}
