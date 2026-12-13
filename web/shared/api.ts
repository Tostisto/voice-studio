export type Rating = 'good' | 'bad';

export interface Sample {
  file: string;
  ready: boolean;
  rating: Rating | null;
  text?: string;
}

export interface Round {
  id: string;
  voice: string;
  text: string;
  status: 'queued' | 'running' | 'done' | 'failed';
  message: string;
  samples: Sample[];
}

export const working = (round: Round) => round.status === 'running' || round.status === 'queued';

export async function send(path: string, body?: unknown, method = body === undefined ? 'GET' : 'POST'): Promise<Response> {
  const audio = body instanceof Blob;
  const response = await fetch(path, {
    method,
    ...(body !== undefined && {
      headers: { 'X-Voice-Lab': '1', 'Content-Type': audio ? 'audio/wav' : 'application/json' },
      body: audio ? body : JSON.stringify(body),
    }),
  });
  if (response.ok) return response;
  const problem = (await response.json().catch(() => null)) as { error?: string; detail?: string } | null;
  throw new Error(problem?.error ?? problem?.detail ?? `The server answered ${response.status}. It may still be starting.`);
}

export const api = async <T = unknown>(path: string, body?: unknown, method?: string) => (await send(path, body, method)).json() as Promise<T>;

export const audioFrom = async (path: string, body: unknown) => (await send(path, body)).blob();
