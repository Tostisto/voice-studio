import type { Option } from '@shared/controls';
import { duration, LEVEL_RANGE_DB } from '@shared/format';
import { voiceName } from '@shared/voices';
import type { Model, Round, Script, State } from './api';

export interface Line {
  index: number;
  text: string;
}

export function linesOf(script: Pick<Script, 'sentences' | 'removed'>): Line[] {
  const removed = new Set(script.removed);
  return script.sentences.map((text, index) => ({ index, text })).filter((line) => !removed.has(line.index));
}

export const modelName = ({ id, trained }: Pick<Model, 'id' | 'trained'>): string =>
  trained ? id.replace(/^[a-z]{2,3}_[A-Z]{2}-|-medium$/g, '') : voiceName(id);

export const unchanged = {
  known: (state: State): string[] => state.datasets.flatMap((d) => d.stamp ?? []),
  complete: (next: State, before: State): State => ({
    ...next,
    datasets: next.datasets.map((d) => before.datasets.find((old) => old.stamp && old.stamp === d.stamp) ?? d),
  }),
};

export function matching(lines: Line[], wanted: string): Line[] {
  const words = wanted.trim().toLowerCase();
  return words ? lines.filter((line) => String(line.index + 1) === words || line.text.toLowerCase().includes(words)) : lines;
}

export const removedOf = (script: Pick<Script, 'sentences' | 'removed'>): Line[] =>
  (script.removed ?? []).map((index) => ({ index, text: script.sentences[index] ?? '' })).filter((line) => line.text);

export function nextTodo(script: Pick<Script, 'sentences' | 'recorded' | 'removed'>, after = -1): number | null {
  const done = new Set(script.recorded);
  const todo = linesOf(script).filter((line) => !done.has(line.index));
  return (todo.find((line) => line.index > after) ?? todo[0])?.index ?? null;
}

export function oldSnapshots(rounds: Round[]): Round[] {
  const newest = rounds.find((r) => r.status === 'done' && !r.baseline);
  return rounds.filter((r) => (r.status === 'done' || r.status === 'failed') && !r.baseline && !r.installed && r !== newest);
}

const LITTLE_AUDIO_SECONDS = 30 * 60;

export const tooLittleAudio = (script: Pick<Script, 'seconds'>) => script.seconds < LITTLE_AUDIO_SECONDS;

export const outcome = (done: string, problems: string[]): string => (problems.length ? `${done}, but it is ${problems.join(' and ')}.` : `${done}.`);

const HEARD = 'check the words, the recogniser heard: ';

export const heardIn = (problems: string[] = []): string | undefined => problems.find((problem) => problem.startsWith(HEARD))?.slice(HEARD.length);

export const CLIP_RATE = 22050;

export const clipFile = (index: number) => `s${String(index).padStart(4, '0')}.wav`;

const RARE_BELOW = 5;
const SOUNDS: Record<string, string[]> = {
  cs: 'a á b c č d ď e é ě f g h ch i í j k l m n ň o ó p r ř s š t ť u ú ů v y ý z ž dz dž'.split(' '),
  en: 'a b ch d e f g h i j k l m n ng o p r s sh t th u v w y z'.split(' '),
};

export function rareSounds(sentences: string[], language: string): string[] {
  const sounds = SOUNDS[language] ?? [];
  const written = new RegExp([...sounds.filter((sound) => sound.length > 1), '\\p{L}'].join('|'), 'gu');
  const counts = new Map<string, number>();
  const count = (sound: string) => counts.get(sound) ?? 0;
  for (const sentence of sentences) {
    for (const sound of sentence.toLowerCase().match(written) ?? []) counts.set(sound, count(sound) + 1);
  }
  return sounds.filter((sound) => count(sound) < RARE_BELOW).toSorted((a, b) => count(a) - count(b));
}

const FEWEST_LEVELS = 40;
const LOUDEST_PEAK_DB = -0.5;
const QUIETEST_PEAK_DB = -20;
const LOUDEST_NOISE_DB = -45;

const decibels = (value: number) => (value - 1) * LEVEL_RANGE_DB;

export function microphoneAdvice(levels: number[]): string[] {
  if (levels.length < FEWEST_LEVELS) return ['Record at least two seconds.'];
  const sorted = levels.toSorted((a, b) => a - b);
  const noise = decibels(sorted[Math.floor(sorted.length / 10)]!);
  const peak = decibels(sorted.at(-1)!);
  const advice: string[] = [];
  if (peak > LOUDEST_PEAK_DB) advice.push('Too loud: turn the input down or move back.');
  if (peak < QUIETEST_PEAK_DB) advice.push('Too quiet: move closer or turn the input up.');
  else if (noise > LOUDEST_NOISE_DB) advice.push('The room is noisy: close windows, stop fans, or find a quieter place.');
  return advice;
}

export function roughly(seconds: number): string {
  const minutes = Math.max(1, Math.round(seconds / 60));
  return minutes < 60 ? `about ${minutes} min` : `about ${Math.floor(minutes / 60)} h ${minutes % 60} min`;
}

export function snapshotClock(
  since: number,
  now: number,
  training: { running: boolean; epoch: number | null },
  minutes: number,
): { since: number; due: boolean } {
  if (!minutes || !training.running || training.epoch === null) return { since: now, due: false };
  const due = now - since >= minutes * 60_000;
  return { since: due ? now : since, due };
}

const LONGEST_SENTENCE_SECONDS = 30;

export function checkLength(seconds: number): void {
  if (seconds <= LONGEST_SENTENCE_SECONDS) return;
  throw new Error(
    `That is ${duration(seconds)} long and one sentence can be ${duration(LONGEST_SENTENCE_SECONDS)}. Upload recordings, below the tracks, cuts a long one.`,
  );
}

export function settingsOf(script: Pick<Script, 'epochs' | 'options'>) {
  const kept = script.options;
  return {
    base: kept?.base ?? '',
    epochs: script.epochs ?? 1000,
    learningRate: kept?.learning_rate ?? 0.0002,
    finalRatio: kept?.final_ratio ?? 0.05,
    melWeight: kept?.mel_weight ?? 45,
    batchSize: kept?.batch_size ?? 16,
    precision: kept?.precision ?? 'fp16',
    saveEvery: kept?.save_every ?? 0,
  };
}

export type Chosen = ReturnType<typeof settingsOf>;

const differ = (one: Chosen, other: Chosen, keys: (keyof Chosen)[]): boolean => keys.some((key) => one[key] !== other[key]);

export const newStage = (kept: Chosen, chosen: Chosen): boolean => differ(kept, chosen, ['epochs', 'learningRate', 'finalRatio', 'melWeight']);

export const NORMAL: Chosen = settingsOf({ epochs: null, options: null });

export const changed = (chosen: Chosen): boolean => differ({ ...chosen, base: NORMAL.base }, NORMAL, Object.keys(NORMAL) as (keyof Chosen)[]);

export const withCurrent = (options: Option<number>[], value: number, label: string): Option<number>[] =>
  options.some((option) => option.id === value) ? options : [...options, { id: value, label }];

export function summaryOf(chosen: Chosen): string {
  const numbers = differ(chosen, NORMAL, ['learningRate', 'finalRatio', 'melWeight', 'batchSize', 'saveEvery']);
  return [`${chosen.epochs} epochs`, chosen.precision === 'full' ? 'full precision' : 'small model', numbers ? 'own learning settings' : '']
    .filter(Boolean)
    .join(', ');
}
