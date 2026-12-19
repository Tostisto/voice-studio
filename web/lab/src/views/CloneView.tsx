import { PlusIcon, TrashIcon } from '@phosphor-icons/react';
import { useState, useSyncExternalStore } from 'react';
import type { Act, Say } from '@shared/actions';
import { api, working } from '@shared/api';
import { askForVoice } from '@shared/ask';
import { Composer } from '@shared/Composer';
import { Button, Choice, useBusy } from '@shared/controls';
import { RailList, Sidebar, type Entry } from '@shared/Frame';
import { languageName } from '@shared/languages';
import { OpenInStudio } from '@shared/links';
import { PHRASES, phrasesIn } from '@shared/phrases';
import { player } from '@shared/player';
import { usePlace, useRemembered } from '@shared/remember';
import { Takes } from '@shared/Takes';
import { TestPhrase } from '@shared/TestPhrase';
import type { Round, State } from '../api';
import { NewVoice } from './NewVoice';

interface Props {
  state: State;
  act: Act;
  say: Say;
}

const LANGUAGES = ['cs', 'en'].map((id) => ({ id, label: languageName(id) }));
const MAX_TEXT = 600;
const TAKES = ['1', '2', '4', '6', '8'];
const takes = (n: string) => (n === '1' ? '1 take' : `${n} takes`);

function progress(round: Round): string {
  const ready = round.samples.filter((s) => s.ready).length;
  if (round.status === 'failed') return 'Failed';
  if (working(round)) return `${ready} of ${round.samples.length} ready`;
  if (!round.samples.some((s) => s.rating)) return takes(String(round.samples.length));
  return `${round.samples.filter((s) => s.rating === 'good').length} of ${round.samples.length} good`;
}

function detail(round: Round): string {
  if (round.status === 'failed') return `Failed: ${round.message}`;
  return working(round) ? `${round.message || 'Waiting for its turn'} ${progress(round)}.` : progress(round);
}

const entry = (round: Round): Entry => ({ id: round.id, title: round.text, lang: round.language, note: progress(round), live: working(round) });

export function CloneView({ state, act, say }: Props) {
  const [adding, setAdding] = useState(false);
  const [place, go] = usePlace({ voice: '', text: '' });
  const [engine, setEngine] = useRemembered('model', '');
  const [text, setText] = useRemembered('text', PHRASES[0].id);
  const [language, setLanguage] = useRemembered('language', 'cs');
  const phrases = phrasesIn(language);
  const speak = (next: string) => {
    if (phrases.some((p) => p.id === text)) setText(phrasesIn(next)[0]?.id ?? '');
    setLanguage(next);
  };
  const [count, setCount] = useRemembered('takes', '4');
  const choose = (voice: string) => {
    go({ voice, text: '' });
    setAdding(false);
  };
  const voice = state.voices.find((v) => v.id === place.voice)?.id ?? state.voices[0]?.id ?? '';
  const installed = state.engines.filter((e) => e.installed);
  const model = installed.find((e) => e.id === engine)?.id ?? installed[0]?.id ?? '';
  const rounds = state.rounds.filter((r) => r.voice === voice);
  const generate = (body: object) =>
    act(
      () => api('/api/rounds', body),
      () => go({ text: '' }),
    );
  const [sending, track] = useBusy();
  const shown = rounds.find((r) => r.id === place.text) ?? rounds[0];

  const more = (round: Round) => generate({ voice, engine: round.engine, language: round.language, text: round.text, count: Number(count), parent: round.id });
  const remove = async () => {
    if (!(await askForVoice(voice, 'The voice sample and every take made from it are removed.'))) return;
    await act(async () => {
      await api('/api/voices/delete', { name: voice });
      say(`${voice} is deleted.`);
    });
  };

  return (
    <main className="page">
      <div className="context">
        <Choice
          bare
          label="Voice"
          value={voice}
          onChange={choose}
          placeholder="No voice yet"
          options={state.voices.map((v) => ({ id: v.id, label: v.id === v.speaker ? v.id : `${v.id} (${v.speaker})` }))}
        />
        <Button quiet onClick={() => setAdding(true)}>
          <PlusIcon aria-hidden /> Add voice
        </Button>
        {voice && (
          <div className="row end">
            <Speed />
            <OpenInStudio voice={language === 'cs' ? `clone-${voice}` : `clone-${voice}-${language}`} />
            <Button quiet aria-label={`Delete the voice ${voice}`} onClick={remove}>
              <TrashIcon size={18} aria-hidden />
            </Button>
          </div>
        )}
      </div>
      {adding && <NewVoice act={act} say={say} close={() => setAdding(false)} done={choose} />}
      {!voice ? (
        <p className="empty">Add a short sample of a voice, then write what it should say.</p>
      ) : (
        <div className="split">
          {shown && (
            <Sidebar label="Your texts">
              <RailList label="Your texts" items={rounds.map(entry)} selected={shown.id} choose={(id) => go({ text: id })} />
            </Sidebar>
          )}
          <div className="split-main">
            <div className="scroll">
              {shown ? (
                <RoundView key={shown.id} round={shown} act={act} more={() => more(shown)} />
              ) : (
                <p className="empty">Write a sentence below and generate a few takes. Mark the ones you like, then ask for more like them.</p>
              )}
            </div>
            <div className="column dock">
              <Composer
                label="Text to say"
                lang={language}
                placeholder={`What should ${voice} say?`}
                value={text}
                onChange={setText}
                maxLength={MAX_TEXT}
                action="Generate"
                busy={sending}
                disabled={!model}
                submit={() => track(generate({ voice, engine: model, language, text, count: Number(count) }))}
              >
                <Choice
                  bare
                  label="Model"
                  value={model}
                  onChange={setEngine}
                  placeholder="No model installed"
                  options={state.engines.map((e) => ({
                    id: e.id,
                    label: e.installed ? e.name : `${e.name} (not installed)`,
                    disabled: !e.installed,
                  }))}
                />
                <Choice bare label="Language" value={language} onChange={speak} options={LANGUAGES} />
                <TestPhrase phrases={phrases} text={text} choose={setText} />
                <Choice bare label="Takes" value={count} onChange={setCount} options={TAKES.map((n) => ({ id: n, label: takes(n) }))} />
                <small className="end">
                  {text.length} / {MAX_TEXT}
                </small>
              </Composer>
              <small className="note">Space plays, arrows move, G good, B bad. Ratings shape the next round. They do not retrain the model.</small>
            </div>
          </div>
        </div>
      )}
    </main>
  );
}

function RoundView({ round, act, more }: { round: Round; act: Act; more: () => unknown }) {
  return (
    <section className="column round">
      <h2 lang={round.language}>{round.text}</h2>
      <div className="row">
        <small className={round.status === 'failed' ? 'problem' : undefined}>{detail(round)}</small>
        {round.status === 'done' && (
          <Button quiet onClick={more}>
            More like the good ones
          </Button>
        )}
      </div>
      <Takes round={round} act={act} />
    </section>
  );
}

function Speed() {
  const { speed } = useSyncExternalStore(player.subscribe, player.snapshot);
  const next = player.nextSpeed();
  return (
    <Button quiet aria-label={`Playback speed ${speed}, change to ${next}`} onClick={() => player.setSpeed(next)}>
      {speed}× speed
    </Button>
  );
}
