import { useState, type KeyboardEvent } from 'react';
import type { Fail } from '@shared/actions';
import { api } from '@shared/api';
import { Button, Choice } from '@shared/controls';
import { duration } from '@shared/format';
import { Sound } from '@shared/Sound';
import type { Piece, Script } from '../api';
import { linesOf } from '../logic';
import { Words } from './Words';

const NEW = 'new';
type Place = number | typeof NEW;

export type PieceAction = 'keep' | 'discard' | 'join' | 'separate';

export const pieceText = (piece: Piece, script: Script) =>
  piece.edited || piece.sentence === null ? piece.text : (script.sentences[piece.sentence] ?? piece.text);

export function PieceTrack(props: {
  script: Script;
  piece: Piece;
  change: (action: PieceAction, body?: object) => Promise<void>;
  reload: () => Promise<unknown>;
  fail: Fail;
}) {
  const { piece, script, fail } = props;
  const [saved, setSaved] = useState(() => pieceText(piece, script));
  const [text, setText] = useState(saved);
  const [place, setPlace] = useState<Place>(piece.sentence ?? NEW);

  const sentence = place === NEW ? null : place;
  const replaces = sentence !== null && script.recorded.includes(sentence);
  const run = (action: PieceAction, body?: object) => props.change(action, body).catch(fail);
  const remember = async (words: string, at: number | null) => {
    try {
      await api('/api/imports/edit', { dataset: script.id, piece: piece.index, text: words, sentence: at });
      setSaved(words);
      await props.reload();
    } catch (error) {
      fail(error);
      throw error;
    }
  };
  const move = (to: Place) => {
    const at = to === NEW ? null : to;
    const words = at === null ? piece.text : script.sentences[at]!;
    setPlace(to);
    setText(words);
    setSaved(words);
    void remember(words, at).catch(() => undefined);
  };
  const keep = () => (text.trim() ? run('keep', { text, sentence }) : undefined);
  const shortcut = (event: KeyboardEvent) => {
    if (event.key === 'Enter' && (event.metaKey || event.ctrlKey)) {
      event.preventDefault();
      event.stopPropagation();
      void keep();
    }
  };
  return (
    <div onKeyDownCapture={shortcut}>
      <Words label="What is said in it" lang={script.language} value={saved} onEdit={setText} save={(words) => remember(words, sentence)} />
      {piece.state === 'rejected' && <p className="problem">Listen closely: {piece.reason}.</p>}
      <Sound url={`/audio/imports/${script.id}/${piece.audio}?parts=${piece.joined}`} label="this piece" />
      <Choice
        label="Where it goes"
        value={place}
        options={[
          { id: NEW, label: 'Add as a new track' },
          ...linesOf(script).map((line) => ({
            id: line.index,
            label: `Recording of ${line.index + 1}. ${line.text}${script.recorded.includes(line.index) ? ' (has one)' : ''}`,
          })),
        ]}
        onChange={move}
      />
      <small>
        {piece.file}
        {piece.joined ? `, ${piece.joined + 1} pieces joined` : piece.start > 0 ? `, from ${duration(piece.start)}` : ''}
        {replaces && '. This replaces the recording that track has. The old one can be brought back.'}
      </small>
      <div className="row">
        <Button primary disabled={!text.trim()} onClick={keep}>
          {replaces ? 'Replace the recording' : 'Keep'}
        </Button>
        <Button disabled={piece.state === 'discarded'} onClick={() => run('discard')}>
          Discard
        </Button>
        <Button disabled={!piece.following} onClick={() => run('join')}>
          Join the next piece
        </Button>
        {piece.joined > 0 && <Button onClick={() => run('separate')}>Separate</Button>}
      </div>
    </div>
  );
}
