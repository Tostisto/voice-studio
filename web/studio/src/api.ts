import { api as request, send } from '@shared/api';

interface Parameter {
  id: string;
  label: string;
  minimum: number;
  maximum: number;
  default: number;
  step: number;
}

export interface Voice {
  id: string;
  displayName: string;
  engine: string;
  language: string;
  trained: boolean;
  license: string;
  credit: string | null;
  parameters: Parameter[] | null;
  adjustableSpeed: boolean;
}

export interface Download {
  id: string;
  name: string;
  languages: string[];
  megabytes: number;
  license: string;
  state: 'available' | 'downloading' | 'installed' | 'failed';
  percent: number;
}

export interface Settings {
  voice: string;
  speed: number;
  pause: number;
  pronunciations: Record<string, string>;
  parameters: Record<string, number>;
}

interface Segment {
  id: string;
  text: string;
  ready: boolean;
  version: string | null;
  voice: string | null;
}

export interface Project extends Omit<Settings, 'parameters'> {
  id: string;
  name: string;
  parameters: Record<string, number> | null;
  segments: Segment[];
}

export interface Summary {
  id: string;
  name: string;
  segments: number;
  updated: string;
}

export type SaveRequest = Settings & { name: string; segments: { id?: string; text: string; voice?: string }[] };

export const projectUrl = (id: string, suffix = '') => `/api/projects/${id}${suffix}`;

export const api = {
  voices: () => request<Voice[]>('/api/voices'),
  projects: () => request<Summary[]>('/api/projects'),
  project: (id: string) => request<Project>(projectUrl(id)),
  create: (body: Settings & { name: string; text: string }) => request<Project>('/api/projects', body),
  save: (id: string, body: SaveRequest) => request<Project>(projectUrl(id), body, 'PUT'),
  remove: async (id: string) => {
    await send(projectUrl(id), undefined, 'DELETE');
  },
  take: (id: string, segment: string) => request<Project>(projectUrl(id, `/segments/${segment}/take`), undefined, 'POST'),
  audio: async (id: string) => (await send(projectUrl(id, '/audio'))).blob(),
  speech: async ({ pause: _, ...body }: Settings & { text: string }) => (await send('/api/speech', body)).blob(),
  spoken: (text: string, pronunciations: Record<string, string>, language: string) =>
    request<{ text: string }>('/api/text/normalize', { text, pronunciations, language }),
  downloads: () => request<Download[]>('/api/downloads'),
  download: async (id: string) => {
    await send(`/api/downloads/${id}`, undefined, 'POST');
  },
};
