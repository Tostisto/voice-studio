import type { Round as Base } from '@shared/api';

export interface Round extends Base {
  engine: string;
  language: string;
}

export interface State {
  engines: { id: string; name: string; installed: boolean }[];
  voices: { id: string; speaker: string }[];
  rounds: Round[];
}
