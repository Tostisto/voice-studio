import { DownloadSimpleIcon, ThumbsDownIcon, ThumbsUpIcon } from '@phosphor-icons/react';
import { useRef, useState } from 'react';
import type { Act } from './actions';
import { api, type Rating, type Round, type Sample } from './api';
import { Sound } from './Sound';

const RATINGS = [
  ['good', ThumbsUpIcon, 'Good'],
  ['bad', ThumbsDownIcon, 'Bad'],
] as const;

function Take({ round, index, sample, lang, act }: { round: Round; index: number; sample: Sample; lang: string; act: Act }) {
  const [chosen, setChosen] = useState<Rating | null>();
  const rating = chosen === undefined ? sample.rating : chosen;
  const latest = useRef(0);
  const rate = (value: Rating) => {
    const mine = ++latest.current;
    const next = rating === value ? null : value;
    setChosen(next);
    void act(() => api('/api/rate', { round: round.id, sample: index, rating: next })).finally(() => {
      if (mine === latest.current) setChosen(undefined);
    });
  };
  const name = `${sample.text ? 'sentence' : 'take'} ${index + 1}`;
  const url = `/audio/rounds/${round.id}/${sample.file}`;
  const making = round.status === 'running' && index === round.samples.findIndex((s) => !s.ready);
  return (
    <li className="lane" data-rating={rating ?? undefined}>
      {sample.text && (
        <p className="lane-text" lang={lang}>
          {sample.text}
        </p>
      )}
      <span className="lane-number">{index + 1}</span>
      {sample.ready ? (
        <Sound url={url} label={name} height={36} rate={rate} />
      ) : (
        <p className="lane-wait" data-making={making || undefined}>
          {round.status === 'failed' ? 'Not generated' : making ? 'Generating…' : 'In the queue'}
        </p>
      )}
      {sample.ready && (
        <div className="rate" role="group" aria-label={name}>
          {RATINGS.map(([value, Icon, label]) => (
            <button key={value} type="button" className="button quiet" aria-label={label} aria-pressed={rating === value} onClick={() => rate(value)}>
              <Icon size={18} weight={rating === value ? 'fill' : 'regular'} aria-hidden />
            </button>
          ))}
          <a className="button quiet" href={url} download={`${round.voice}-${index + 1}.wav`} aria-label={`Download ${name}`}>
            <DownloadSimpleIcon size={18} aria-hidden />
          </a>
        </div>
      )}
    </li>
  );
}

export function Takes({ round, lang = 'cs', act }: { round: Round; lang?: string; act: Act }) {
  return (
    <ol className="lanes">
      {round.samples.map((sample, index) => (
        <Take key={sample.file} round={round} index={index} sample={sample} lang={lang} act={act} />
      ))}
    </ol>
  );
}
