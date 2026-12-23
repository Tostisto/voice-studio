import { DownloadSimpleIcon, TrashIcon } from '@phosphor-icons/react';
import { useState, type ReactNode } from 'react';
import type { Act, Say } from '@shared/actions';
import { api, working } from '@shared/api';
import { ask } from '@shared/ask';
import { Button } from '@shared/controls';
import { OpenInStudio } from '@shared/links';
import { useRemembered } from '@shared/remember';
import { Takes } from '@shared/Takes';
import type { Round } from '../api';
import { oldSnapshots } from '../logic';
import { Compare } from './Compare';

export function Snapshots({ rounds, lang, act, say, children }: { rounds: Round[]; lang: string; act: Act; say: Say; children?: ReactNode }) {
  const [pair, setPair] = useState<[Round, Round] | null>(null);
  const [opened, setOpened] = useRemembered<Record<string, boolean>>('snapshots', {}, sessionStorage);
  const finished = rounds.filter((r) => r.status === 'done');
  const old = oldSnapshots(rounds);

  const remove = (gone: Round[], said: string) =>
    act(async () => {
      await api('/api/train/snapshots/delete', { rounds: gone.map((r) => r.id) });
      say(said);
    });

  const removeOld = async () => {
    const one = old.length === 1;
    const question = one ? 'Delete the old snapshot?' : `Delete ${old.length} old snapshots?`;
    const what = `${old.map((r) => r.text).join(', ')} and their audio are removed. The newest one, the one in Studio and the stock voice stay. This cannot be undone.`;
    if (await ask({ question, what, action: 'Delete' })) await remove(old, one ? '1 snapshot is deleted.' : `${old.length} snapshots are deleted.`);
  };

  if (pair) return <Compare pair={pair} lang={lang} act={act} close={() => setPair(null)} />;
  return (
    <section>
      <div className="row">
        <h3>Snapshots</h3>
        <div className="row end">
          {finished.length >= 2 && <Button onClick={() => setPair([finished[0]!, finished[1]!])}>Compare the newest two</Button>}
          {old.length > 0 && (
            <Button quiet onClick={removeOld}>
              Delete {old.length} old
            </Button>
          )}
          {children}
        </div>
      </div>
      <small>
        {rounds.length
          ? 'The voice as it was at each moment, reading the same six sentences.'
          : 'A snapshot reads six sentences with the voice as it is now, so you can hear it.'}
      </small>
      {rounds.map((round, index) => {
        const open = opened[round.id] ?? index === 0;
        return (
          <details
            key={round.id}
            open={open}
            onToggle={({ currentTarget }) => currentTarget.open !== open && setOpened((all) => ({ ...all, [round.id]: currentTarget.open }))}
          >
            <summary>
              {round.text} <small className={round.status === 'failed' ? 'problem' : undefined}>{facts(round)}</small>
            </summary>
            {open && (
              <>
                <Actions round={round} act={act} say={say} remove={() => remove([round], `${round.text} is deleted.`)} />
                <Takes round={round} lang={lang} act={act} />
              </>
            )}
          </details>
        );
      })}
    </section>
  );
}

function Actions({ round, act, say, remove }: { round: Round; act: Act; say: Say; remove: () => unknown }) {
  if (working(round)) return null;
  const voice = round.installed;
  return (
    <div className="row">
      {round.status === 'done' && !round.baseline && (
        <>
          {voice ? (
            <OpenInStudio voice={voice} />
          ) : (
            <Button
              onClick={() =>
                act(async () => {
                  await api('/api/train/install', { round: round.id });
                  say(`${round.text} is now the voice in Studio.`);
                })
              }
            >
              Install in Voice Studio
            </Button>
          )}
          <a className="button" href={`/api/package?round=${round.id}`} download>
            <DownloadSimpleIcon aria-hidden /> Download the voice
          </a>
        </>
      )}
      <Button
        quiet
        aria-label={`Delete ${round.text}`}
        onClick={async () => {
          const what = `Its audio and ratings are removed. ${voice ? 'The voice stays in Studio, and other snapshots can still replace it. ' : ''}This cannot be undone.`;
          if (await ask({ question: `Delete ${round.text}?`, what, action: 'Delete' })) await remove();
        }}
      >
        <TrashIcon size={18} aria-hidden />
      </Button>
    </div>
  );
}

function facts(round: Round): string {
  if (round.status === 'failed') return `Failed: ${round.message}`;
  if (working(round)) return `${round.message || 'Waiting for its turn'} ${round.samples.filter((s) => s.ready).length} of ${round.samples.length} ready`;
  const good = round.samples.filter((s) => s.rating === 'good').length;
  const rated = round.samples.some((s) => s.rating);
  return [
    round.installed ? 'In Voice Studio' : '',
    rated ? `${good} of ${round.samples.length} good` : 'Not rated yet',
    round.comparisons ? `preferred ${round.wins} of ${round.comparisons}` : '',
    round.score === undefined ? '' : `recogniser misses ${(round.score * 100).toFixed(0)} %`,
  ]
    .filter(Boolean)
    .join(', ');
}
