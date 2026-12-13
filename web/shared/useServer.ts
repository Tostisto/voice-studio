import { useCallback, useEffect, useRef, useState } from 'react';
import type { Act, Fail, Say } from './actions';
import { api } from './api';
import { messageOf } from './format';
import type { Notice } from './Frame';

const POLL_MS = 3000;
const BUSY_POLL_MS = 1000;
const NOTICE_MS = 5000;

interface Saving<State> {
  known: (state: State) => string[];
  complete: (next: State, before: State) => State;
}

export function useServer<State>(isBusy: (state: State) => boolean, saving?: Saving<State>) {
  const [state, setState] = useState<State | null>(null);
  const [lost, setLost] = useState('');
  const [said, setSaid] = useState<{ text: string; bad: boolean } | null>(null);

  const say: Say = useCallback((text, bad = false) => setSaid(text ? { text, bad } : null), []);
  const fail: Fail = useCallback((error) => say(messageOf(error), true), [say]);
  const delay = useRef(POLL_MS);
  const asked = useRef(0);
  const applied = useRef(0);
  const latest = useRef<State | null>(null);
  const refresh = useCallback(async () => {
    const mine = ++asked.current;
    const before = latest.current;
    const known = before && saving ? saving.known(before) : [];
    try {
      const answer = await api<State>(known.length ? `/api/state?known=${known.join(',')}` : '/api/state');
      setLost('');
      if (mine < applied.current) return;
      const next = before && saving ? saving.complete(answer, before) : answer;
      latest.current = next;
      applied.current = mine;
      delay.current = isBusy(next) ? BUSY_POLL_MS : POLL_MS;
      setState(next);
    } catch (error) {
      setLost(messageOf(error));
    }
  }, [isBusy, saving]);
  const act: Act = useCallback((run, after) => run().then(refresh).then(after).catch(fail), [refresh, fail]);

  useEffect(() => {
    let timer: number;
    let stopped = false;
    const poll = async () => {
      await refresh();
      if (!stopped) timer = window.setTimeout(() => void poll(), delay.current);
    };
    void poll();
    return () => {
      stopped = true;
      clearTimeout(timer);
    };
  }, [refresh]);

  useEffect(() => {
    if (!said || said.bad) return;
    const timer = window.setTimeout(() => setSaid(null), NOTICE_MS);
    return () => clearTimeout(timer);
  }, [said]);

  const notice: Notice | null = lost ? { text: lost, bad: true } : said && { ...said, dismiss: () => setSaid(null) };
  return { state, notice, say, fail, act, refresh };
}
