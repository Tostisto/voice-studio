import { useState } from 'react';
import type { Act } from '@shared/actions';
import { api } from '@shared/api';
import { Button } from '@shared/controls';
import { Sound } from '@shared/Sound';
import type { Round } from '../api';

export function Compare(props: { pair: [Round, Round]; lang: string; act: Act; close: () => void }) {
  const [first, second] = props.pair;
  const count = Math.min(first.samples.length, second.samples.length);
  const [swapped] = useState(() => Array.from({ length: count }, () => Math.random() < 0.5));
  const [picks, setPicks] = useState<string[]>([]);
  const index = picks.length;

  if (index >= count) {
    const wins = (round: Round) => picks.filter((id) => id === round.id).length;
    return (
      <section>
        <h3>{wins(first) === wins(second) ? 'A tie' : `${(wins(first) > wins(second) ? first : second).text} sounded better`}</h3>
        <p>
          {first.text}: {wins(first)} of {count}. {second.text}: {wins(second)} of {count}.
        </p>
        <Button primary onClick={props.close}>
          Done
        </Button>
      </section>
    );
  }

  const sides = swapped[index] ? [second, first] : [first, second];
  const pick = (winner: Round, loser: Round) => {
    setPicks([...picks, winner.id]);
    void props.act(() => api('/api/compare', { winner: winner.id, loser: loser.id }));
  };
  return (
    <section>
      <p>
        Sentence {index + 1} of {count}. Which sounds more like a person?
      </p>
      <p className="spoken-line" lang={props.lang}>
        {first.samples[index]!.text}
      </p>
      {sides.map((round, side) => {
        const letter = side === 0 ? 'A' : 'B';
        return (
          <div className="side" key={letter}>
            <strong>{letter}</strong>
            <Sound url={`/audio/rounds/${round.id}/${round.samples[index]!.file}`} label={letter} height={40} />
            <Button onClick={() => pick(round, sides[1 - side]!)}>{letter} is better</Button>
          </div>
        );
      })}
      <Button quiet onClick={props.close}>
        Stop comparing
      </Button>
    </section>
  );
}
