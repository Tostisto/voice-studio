import { useCallback, useEffect, useState } from 'react';
import type { Fail } from '@shared/actions';
import { api } from '@shared/api';
import type { Piece, Script } from './api';

async function waitingPieces(dataset: string): Promise<Piece[]> {
  const { import: loaded } = await api<{ import: { pieces: Piece[] } | null }>(`/api/imports?dataset=${dataset}`);
  return (loaded?.pieces ?? []).filter((piece) => piece.state !== 'kept');
}

export function usePieces(script: Script, fail: Fail) {
  const [pieces, setPieces] = useState<Piece[]>([]);
  const found = script.import;
  const load = useCallback(async () => {
    const waiting = await waitingPieces(script.id);
    setPieces(waiting);
    return waiting;
  }, [script.id]);
  const changed = found ? `${found.pieces} ${found.open}` : '';
  useEffect(() => {
    const waiting = changed ? waitingPieces(script.id) : Promise.resolve([]);
    waiting.then(setPieces).catch(fail);
  }, [changed, script.id, fail]);
  return [pieces, load] as const;
}
