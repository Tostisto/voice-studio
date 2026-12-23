import { useCallback, useEffect, useState } from 'react';
import type { Fail } from '@shared/actions';
import { api } from '@shared/api';
import { ask } from '@shared/ask';
import { Button, Choice, Text, useBusy } from '@shared/controls';
import { languagesOf } from '@shared/languages';
import { phrasesIn } from '@shared/phrases';
import { Sound } from '@shared/Sound';
import { voiceName } from '@shared/voices';
import type { Listening } from '../api';

const POLL_MS = 2000;

const FEWEST = 2;
const MOST = 20;
const DEFAULT_LANGUAGE = 'cs';
const sentencesIn = (language: string) =>
  phrasesIn(language)
    .map((phrase) => phrase.id)
    .join('\n');

const compared = (times: number) => (times === 0 ? 'not heard yet' : `${times} comparison${times === 1 ? '' : 's'}`);

export function ListeningView({ installed, fail }: { installed: string[]; fail: Fail }) {
  const [test, setTest] = useState<Listening | null>();
  const [reveal, setReveal] = useState(false);
  const [lost, setLost] = useState(false);
  const load = useCallback(
    () =>
      api<{ test: Listening | null }>(`/api/listening${reveal ? '?reveal=1' : ''}`).then(
        (found) => {
          setLost(false);
          setTest(found.test);
        },
        (error: unknown) => {
          setLost(true);
          fail(error);
        },
      ),
    [reveal, fail],
  );
  useEffect(() => void load(), [load]);
  const making = test?.status === 'making';
  useEffect(() => {
    if (!making) return;
    const timer = window.setInterval(() => void load(), POLL_MS);
    return () => clearInterval(timer);
  }, [making, load]);

  if (test === undefined) return lost ? <Button onClick={() => void load()}>Try again</Button> : <p>Loading the test…</p>;
  if (test === null) return <NewTest installed={installed} load={load} fail={fail} />;
  const remove = (label: string) => (
    <Button
      quiet
      onClick={async () => {
        if (!(await ask({ question: 'Remove this test?', what: 'Its recordings and your choices are deleted. No voice is touched.', action: 'Remove' })))
          return;
        await api('/api/listening/remove', {}).then(() => (setReveal(false), load()), fail);
      }}
    >
      {label}
    </Button>
  );
  const { question } = test;
  if (!question) {
    return (
      <div className="form">
        <h3>{making ? test.message : 'The test could not be prepared'}</h3>
        <p>{making ? 'Cloned voices are slow. The others take seconds each.' : test.message}</p>
        {making && <progress aria-label="Working" />}
        {remove(making ? 'Stop and remove it' : 'Remove it')}
      </div>
    );
  }

  const answer = (value: 'first' | 'second' | 'same') => api('/api/listening/choose', { turn: test.made, answer: value }).then(load, fail);
  return (
    <div className="form">
      <p>
        {test.made} {test.made === 1 ? 'choice' : 'choices'} made. About {test.wanted} give a first ranking. {test.message}
      </p>
      <h3>Which sounds more like a person?</h3>
      <p className="spoken-line" lang={test.language}>
        {question.sentence}
      </p>
      {(['first', 'second'] as const).map((side) => {
        const letter = side === 'first' ? 'A' : 'B';
        return (
          <div className="side" key={`${test.made}-${side}`}>
            <strong>{letter}</strong>
            <Sound url={`/audio/listening/test/${question[side]}`} label={letter} height={40} />
            <Button onClick={() => answer(side)}>{letter} is better</Button>
          </div>
        );
      })}
      <div className="row">
        <Button onClick={() => answer('same')}>I can’t tell them apart</Button>
        <Button onClick={() => setReveal(!reveal)}>{reveal ? 'Hide the ranking' : 'Show the ranking'}</Button>
        {remove('Remove the test')}
      </div>
      {test.ranking && (
        <ol>
          {test.ranking.map((voice) => (
            <li key={voice.name}>
              {voiceName(voice.name)} <small>{compared(voice.heard)}</small>
            </li>
          ))}
        </ol>
      )}
    </div>
  );
}

interface Contestant {
  id: string;
  name: string;
  language: string;
}

function NewTest({ installed, load, fail }: { installed: string[]; load: () => Promise<void>; fail: Fail }) {
  const [voices, setVoices] = useState<Contestant[] | null>();
  const [chosen, setChosen] = useState(installed);
  const [wanted, setWanted] = useState(DEFAULT_LANGUAGE);
  const [edited, setEdited] = useState<string | null>(null);
  const [starting, track] = useBusy();
  const find = useCallback(() => {
    api<{ voices: Contestant[] }>('/api/listening/voices').then(
      (found) => setVoices(found.voices),
      () => setVoices(null),
    );
  }, []);
  useEffect(find, [find]);
  const findAgain = () => {
    setVoices(undefined);
    find();
  };
  const languages = languagesOf(voices?.map((voice) => voice.language) ?? []);
  const language = languages.find(({ id }) => id === wanted)?.id ?? languages[0]?.id ?? wanted;
  const sentences = edited ?? sentencesIn(language);
  const speaking = voices?.filter((voice) => voice.language === language) ?? [];
  const picked = speaking.filter((voice) => chosen.includes(voice.id)).map((voice) => voice.id);
  const speak = (next: string) => {
    setWanted(next);
    setEdited(null);
  };
  const fits = picked.length >= FEWEST && picked.length <= MOST;
  return (
    <form
      className="form"
      onSubmit={(event) => {
        event.preventDefault();
        track(api('/api/listening/start', { voices: picked, sentences }).then(load, fail));
      }}
    >
      <p>Each voice reads the same sentences. You hear two at a time, without names, and pick the better one.</p>
      {languages.length > 1 && <Choice label="Language" value={language} options={languages} onChange={speak} />}
      <fieldset>
        <legend>Voices</legend>
        {speaking.map((voice) => (
          <label key={voice.id} className="check">
            <input
              type="checkbox"
              checked={chosen.includes(voice.id)}
              onChange={({ target }) => setChosen(target.checked ? [...chosen, voice.id] : chosen.filter((id) => id !== voice.id))}
            />
            {voiceName(voice.name)}
          </label>
        ))}
        {voices === undefined && <p>Asking Voice Studio…</p>}
        {voices === null && (
          <>
            <p className="problem">Voice Studio did not answer. Start it, then try again.</p>
            <Button onClick={findAgain}>Try again</Button>
          </>
        )}
      </fieldset>
      <Text label="Sentences, one per line" name="sentences" lines={6} lang={language} value={sentences} onChange={setEdited} />
      <div className="row">
        <Button primary type="submit" disabled={!fits} busy={starting}>
          Prepare the test
        </Button>
        {voices && !fits && (
          <small>
            Choose {FEWEST} to {MOST} voices.
          </small>
        )}
      </div>
    </form>
  );
}
