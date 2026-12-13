import { act, fireEvent, screen } from '@testing-library/react';
import { vi } from 'vitest';

type Answer = (body: unknown, url: URL) => unknown;

export function serve(answers: Record<string, Answer>) {
  const asked: { path: string; body: unknown }[] = [];
  vi.stubGlobal('fetch', async (address: string, options: RequestInit = {}) => {
    const url = new URL(address, location.origin);
    const path = `${options.method ?? 'GET'} ${url.pathname}`;
    const body: unknown = typeof options.body === 'string' ? JSON.parse(options.body) : options.body;
    asked.push({ path: `${path}${url.search}`, body });
    const answer = answers[path];
    return answer ? Response.json((await answer(body, url)) ?? {}) : Response.json({ error: `No answer for ${path}` }, { status: 404 });
  });
  return asked;
}

export function browser() {
  localStorage.clear();
  sessionStorage.clear();
  history.replaceState(null, '', '/');
  Element.prototype.scrollIntoView = () => undefined;
  URL.createObjectURL = () => 'blob:sound';
  URL.revokeObjectURL = () => undefined;
}

export const press = (name: string | RegExp) => act(async () => fireEvent.click(screen.getByRole('button', { name })));

export const type = (label: string | RegExp, value: string) => act(async () => fireEvent.change(screen.getByLabelText(label), { target: { value } }));
