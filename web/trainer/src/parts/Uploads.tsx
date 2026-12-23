import type { Act, Fail, Say } from '@shared/actions';
import { api } from '@shared/api';
import { ask } from '@shared/ask';
import { Button } from '@shared/controls';
import { duration } from '@shared/format';
import type { Piece, Script, Track } from '../api';
import { outcome } from '../logic';
import { PieceTrack, pieceText, type PieceAction } from './PieceTrack';
import { TrackRow } from './TrackRow';

const pieceId = (index: number) => `piece-${index}`;

export function Uploads(props: {
  script: Script;
  tracks: Track[];
  pieces: Piece[];
  load: () => Promise<Piece[]>;
  chosen: string;
  open: (id: string) => void;
  finished: () => void;
  act: Act;
  say: Say;
  fail: Fail;
  refresh: () => Promise<void>;
}) {
  const { script, tracks, pieces, load, chosen, open, act, say, fail } = props;
  const waiting = pieces.filter((piece) => piece.state !== 'discarded');

  async function change(index: number, action: PieceAction, body: object = {}) {
    const { problems = [] } = await api<{ problems?: string[] }>(`/api/imports/${action}`, { dataset: script.id, piece: index, ...body });
    const now = await load();
    await props.refresh();
    if (action === 'keep' || action === 'discard') {
      const left = now.filter((piece) => piece.state !== 'discarded');
      const next = left.find((piece) => piece.index > index) ?? left[0];
      if (next) open(pieceId(next.index));
      else props.finished();
    }
    if (action === 'keep') say(outcome('Kept', problems), problems.length > 0);
  }

  const keepAll = () =>
    act(async () => {
      const { kept, left } = await api<{ kept: number; left: number }>('/api/imports/keep-all', { dataset: script.id });
      await load();
      say(`${kept} kept.${left ? ` ${left} still need you: they would replace a recording or did not pass a check.` : ''}`, left > 0);
    });

  const removeAll = async () => {
    const what = 'What is still being read and every piece you have not kept are deleted. Tracks you kept stay.';
    if (!(await ask({ question: 'Remove the uploaded recordings?', what, action: 'Remove' }))) return;
    await act(async () => {
      await api('/api/imports/remove', { dataset: script.id });
      say('The uploaded recordings are removed.');
    });
  };

  return (
    <section aria-label="Uploaded recordings">
      <div className="row">
        <h3>{waiting.length ? `${waiting.length} uploaded to check` : 'Uploaded recordings'}</h3>
        {waiting.length > 1 && <Button onClick={keepAll}>Keep all</Button>}
        <Button quiet onClick={removeAll}>
          Remove
        </Button>
      </div>
      <ul>
        {tracks.map((track) => (
          <li key={track.id} className={track.status === 'failed' ? 'problem' : undefined}>
            {track.file && `${track.file}: `}
            {track.message}
          </li>
        ))}
      </ul>
      <ul>
        {pieces.map((piece) => {
          const id = pieceId(piece.index);
          return (
            <li key={id} tabIndex={-1} data-track={id} data-open={id === chosen || undefined}>
              {id === chosen ? (
                <PieceTrack
                  key={piece.joined}
                  script={script}
                  piece={piece}
                  change={(action, body) => change(piece.index, action, body)}
                  reload={load}
                  fail={fail}
                />
              ) : (
                <TrackRow
                  id={id}
                  number=""
                  text={pieceText(piece, script)}
                  lang={script.language}
                  note={`${stateOf(piece)}, ${duration(piece.seconds)}`}
                  open={open}
                />
              )}
            </li>
          );
        })}
      </ul>
    </section>
  );
}

function stateOf({ state }: Piece): string {
  if (state === 'discarded') return 'Discarded';
  return state === 'rejected' ? 'Check it' : 'Not kept yet';
}
