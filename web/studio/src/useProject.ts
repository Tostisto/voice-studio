import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { Fail } from '@shared/actions';
import { api, type Project, type Settings } from './api';

export interface Sentence {
  key: string;
  text: string;
  voice: string;
}

const TYPING_PAUSE_MS = 800;

let saving: Promise<unknown> = Promise.resolve();
export const settled = () => saving.catch(() => undefined);

export function useProject(initial: Project, settings: Settings, revision: number, fail: Fail) {
  const [drafts, setDrafts] = useState<Sentence[]>(() => initial.segments.map((s) => ({ key: s.id, text: s.text, voice: s.voice ?? '' })));
  const [name, setName] = useState(initial.name);
  const [server, setServer] = useState(initial);
  const latest = useRef({ drafts, name, settings });
  useLayoutEffect(() => {
    latest.current = { drafts, name, settings };
  }, [drafts, name, settings]);
  const stored = useRef(initial);
  const ids = useRef(new Map(initial.segments.map((s) => [s.id, s.id])));

  const receive = useCallback((theirs: Project) => {
    const before = new Map(stored.current.segments.map((s) => [s.id, s]));
    const now = new Map(theirs.segments.map((s) => [s.id, s]));
    stored.current = theirs;
    setServer(theirs);
    const next = latest.current.drafts.map((d) => {
      const id = ids.current.get(d.key) ?? '';
      const [old, found] = [before.get(id), now.get(id)];
      const untouched = old && d.text === old.text && d.voice === (old.voice ?? '');
      if (!found || !untouched || (found.text === old.text && found.voice === old.voice)) return d;
      return { ...d, text: found.text, voice: found.voice ?? '' };
    });
    if (next.every((d, index) => d === latest.current.drafts[index])) return;
    latest.current.drafts = next;
    setDrafts(next);
  }, []);

  const sync = useCallback(() => {
    saving = settled().then(async () => receive(await api.project(initial.id)));
    void settled();
  }, [initial.id, receive]);

  const save = useCallback(() => {
    const next = settled().then(async () => {
      receive(await api.project(initial.id));
      const { drafts: all, name: title, settings: chosen } = latest.current;
      const sent = all.filter((d) => ids.current.get(d.key) || d.text.trim());
      const project = await api.save(initial.id, {
        ...chosen,
        name: title.trim() ? title : stored.current.name,
        segments: sent.map((d) => ({
          id: ids.current.get(d.key) || undefined,
          text: d.text.trim() ? d.text : (stored.current.segments.find((s) => s.id === ids.current.get(d.key))?.text ?? ''),
          voice: d.voice || undefined,
        })),
      });
      sent.forEach((d, index) => ids.current.set(d.key, project.segments[index]?.id ?? ''));
      stored.current = project;
      setServer(project);
      return project;
    });
    saving = next;
    return next;
  }, [initial.id, receive]);

  const [edits, setEdits] = useState(0);
  const seen = useRef(`${revision}:0`);
  useEffect(() => {
    if (seen.current === `${revision}:${edits}`) return;
    seen.current = `${revision}:${edits}`;
    save().catch(fail);
  }, [revision, edits, save, fail]);

  const change = (next: Sentence[]) => {
    latest.current.drafts = next;
    setDrafts(next);
  };
  const commit = useCallback(() => setEdits((n) => n + 1), []);

  const typed = useRef({ drafts, name });
  useEffect(() => {
    if (typed.current.drafts === drafts && typed.current.name === name) return;
    typed.current = { drafts, name };
    const pause = window.setTimeout(commit, TYPING_PAUSE_MS);
    return () => clearTimeout(pause);
  }, [drafts, name, commit]);

  return {
    drafts,
    name,
    setName,
    save,
    sync,
    commit,
    idOf: (key: string) => ids.current.get(key),
    has: (key: string) => latest.current.drafts.some((d) => d.key === key),
    segment: (draft: Sentence) => server.segments.find((s) => s.id === ids.current.get(draft.key)),
    edit: (key: string, values: Partial<Sentence>) => change(latest.current.drafts.map((d) => (d.key === key ? { ...d, ...values } : d))),
    move: (from: number, to: number) => {
      const next = [...latest.current.drafts];
      next.splice(to, 0, ...next.splice(from, 1));
      change(next);
      commit();
    },
    add: (after: number) => {
      const next = [...latest.current.drafts];
      next.splice(after + 1, 0, { key: crypto.randomUUID(), text: '', voice: '' });
      change(next);
    },
    remove: (key: string) => {
      change(latest.current.drafts.filter((d) => d.key !== key));
      commit();
    },
    take: async (key: string) => {
      if (!latest.current.drafts.find((d) => d.key === key)?.text.trim()) throw new Error('Write the sentence first.');
      await save();
      receive(await api.take(initial.id, ids.current.get(key)!));
    },
  };
}
