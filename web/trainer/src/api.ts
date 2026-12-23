import type { Round as Base } from '@shared/api';

export interface Round extends Base {
  installed?: string;
  baseline?: boolean;
  wins?: number;
  comparisons?: number;
  score?: number;
}

export interface Script {
  id: string;
  stamp?: string;
  language: string;
  speaker: string;
  sentences: string[];
  recorded: number[];
  lengths: Record<number, number>;
  removed?: number[];
  seconds: number;
  flagged?: Record<string, string[]>;
  previous: number[];
  epochs: number | null;
  failed: boolean;
  complete: boolean;
  pronunciations?: Record<string, string>;
  options: TrainingOptions | null;
  history: { stage: number; epoch: number; distance: number }[];
  checkpoint: boolean;
  import: { tracks: Track[]; pieces: number; open: number } | null;
}

export interface Model {
  id: string;
  bytes: number;
  license: string;
  credit: string;
  trained: boolean;
  variety: number;
  rhythm: number;
  pronunciations: Record<string, string>;
}

interface TrainingOptions {
  base: string;
  learning_rate: number;
  final_ratio: number;
  mel_weight: number;
  batch_size: number;
  precision: string;
  save_every: number;
}

export interface Track {
  id: string;
  file: string;
  status: 'cutting' | 'done' | 'failed';
  message: string;
}

export interface Piece {
  index: number;
  file: string;
  audio: string;
  start: number;
  seconds: number;
  text: string;
  edited: boolean;
  state: 'todo' | 'kept' | 'discarded' | 'rejected';
  reason: string;
  sentence: number | null;
  joined: number;
  following: boolean;
}

export interface Listening {
  language: string;
  status: 'making' | 'ready' | 'failed';
  message: string;
  made: number;
  wanted: number;
  question?: { sentence: string; first: string; second: string };
  ranking?: { name: string; strength: number; heard: number }[];
}

export interface Language {
  id: string;
  label: string;
  missing: string;
}

export interface State {
  languages: Language[];
  models: Model[];
  rounds: Round[];
  datasets: Script[];
  training: {
    running: boolean;
    name: string | null;
    epoch: number | null;
    seconds: number | null;
    remaining: number | null;
    target: number | null;
    failed: boolean;
    log: string;
  };
}
