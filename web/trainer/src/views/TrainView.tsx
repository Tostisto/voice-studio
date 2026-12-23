import { useState } from 'react';
import type { Act, Say } from '@shared/actions';
import { api } from '@shared/api';
import { Button, Choice, Text, useBusy } from '@shared/controls';
import { duration, messageOf } from '@shared/format';
import { languageName } from '@shared/languages';
import { appUrl } from '@shared/links';
import { useRemembered } from '@shared/remember';
import { respellingLines, strictRespellings } from '@shared/respellings';
import type { Script, State } from '../api';
import { newStage, roughly, settingsOf, summaryOf, tooLittleAudio, type Chosen } from '../logic';
import { Progress } from '../parts/Progress';
import { Snapshots } from '../parts/Snapshots';
import { Setting, TrainingSettings } from '../parts/TrainingSettings';

interface Props {
  state: State;
  script: Script;
  act: Act;
  say: Say;
  auto: number;
  setAuto: (minutes: number) => void;
  record: () => void;
}

const MINIMUM_TAKES = 10;

export function TrainView({ state, script, act, say, auto, setAuto, record }: Props) {
  const { training } = state;
  const takes = script.recorded.length;
  const flagged = Object.keys(script.flagged ?? {}).length;
  const snapshots = state.rounds.filter((r) => r.voice === script.id);
  const latest = training.name === script.id;
  const here = training.running && latest;
  const other = training.running && !latest ? training.name : null;
  const started = script.epochs !== null;
  const { complete } = script;

  const bases = state.datasets.filter((d) => d.id !== script.id && d.language === script.language && d.checkpoint).map((d) => d.id);
  const usable = (settings: Chosen): Chosen => (script.checkpoint || bases.includes(settings.base) ? settings : { ...settings, base: '' });
  const kept = usable(settingsOf(script));
  const [remembered, setChosen] = useRemembered(`training ${script.id}`, kept, sessionStorage);
  const chosen = usable({ ...kept, ...remembered });
  const [open, setOpen] = useRemembered(`training settings ${script.id}`, !started, sessionStorage);
  const restarts = started && script.checkpoint && (complete || newStage(kept, chosen));
  const recordFirst = complete && tooLittleAudio(script);

  const setup = state.languages.find((language) => language.id === script.language)?.missing;
  const missing = MINIMUM_TAKES - takes;
  if (missing > 0 && !training.running && !script.checkpoint) {
    return (
      <div className="scroll">
        <h3>{takes ? `Record ${missing} more to start` : 'Record this voice first'}</h3>
        <p>Ten sentences are enough to try training. A voice that sounds good needs 1 to 3 hours of reading.</p>
        <Button primary onClick={record}>
          Go to the recordings
        </Button>
      </div>
    );
  }

  const stop = () => act(() => api('/api/train/stop', {}));
  const failed = script.failed || (training.failed && latest);
  const status = setup
    ? `Training in ${languageName(script.language)} is not set up on this computer`
    : here
      ? 'Training'
      : failed
        ? 'The last training failed'
        : complete
          ? 'Training is finished'
          : script.checkpoint
            ? 'Training is stopped'
            : 'Ready to train';
  const action = !started ? 'Start training' : complete ? 'Train more' : restarts ? 'Start a new stage' : 'Continue training';

  return (
    <div className="scroll training">
      <section className="stack">
        <div className="train-head">
          <div>
            <h3>{status}</h3>
            <small>
              {duration(script.seconds)} of audio from {takes} sentences{flagged > 0 && `, ${flagged} to check`}
            </small>
          </div>
          <div className="row">
            {recordFirst && !here && (
              <Button primary onClick={record}>
                Add recordings
              </Button>
            )}
            {here ? (
              <Button onClick={stop}>Stop</Button>
            ) : (
              <Button
                primary={!recordFirst}
                disabled={Boolean(setup) || training.running || missing > 0}
                onClick={() => act(() => api('/api/train/start', { name: script.id, ...chosen }))}
              >
                {action}
              </Button>
            )}
          </div>
        </div>
        {here && (
          <div>
            <progress aria-label="Epochs done" max={training.target ?? undefined} value={training.target ? (training.epoch ?? 0) : undefined} />
            <small className="train-facts">
              <span>{training.epoch === null ? 'Getting ready…' : `Epoch ${training.epoch} of ${training.target}`}</span>
              <span>
                {roughly(training.seconds ?? 0)} so far{training.remaining !== null && `, ${roughly(training.remaining)} left`}
              </span>
            </small>
          </div>
        )}
        {setup && <p>{messageOf(setup)}</p>}
        {failed && !here && <p className="problem">The log below says why. It is also in models/piper-training/runs/{script.id}.log.</p>}
        {other && (
          <div className="row">
            <span>{other} is training now, and only one voice can train at a time.</span>
            <Button onClick={stop}>Stop training {other}</Button>
          </div>
        )}
        {restarts && !training.running && (
          <p>
            {complete
              ? `Train more runs another ${chosen.epochs} epochs from where the voice is now.`
              : 'You changed the settings. The voice keeps what it has learned, and the epochs count from 0 again.'}
          </p>
        )}
        {tooLittleAudio(script) ? (
          <p>
            This much audio is enough to try, but the voice will sound robotic. Aim for an hour or more, or <a href={appUrl('lab')}>clone the voice</a> from a
            short sample.
          </p>
        ) : (
          !started && <p>An hour of audio trains for about a day. You can stop and continue whenever you like.</p>
        )}
        <Progress history={script.history} />
      </section>
      <section>
        <details open={open} onToggle={({ currentTarget, target }) => target === currentTarget && setOpen(currentTarget.open)}>
          <summary>
            <strong>Settings</strong> {summaryOf(chosen)}
          </summary>
          {here && <p>Changes apply the next time you start.</p>}
          <TrainingSettings
            language={script.language}
            chosen={chosen}
            change={(values) => setChosen((now) => ({ ...now, ...values }))}
            bases={bases}
            startedFrom={script.checkpoint ? kept.base : null}
          >
            <AutoSnapshots auto={auto} setAuto={setAuto} />
          </TrainingSettings>
        </details>
      </section>
      {(script.checkpoint || snapshots.length > 0) && (
        <Snapshots rounds={snapshots} lang={script.language} act={act} say={say}>
          {script.checkpoint && <Button onClick={() => act(() => api('/api/train/snapshot', { name: script.id }))}>Make a snapshot</Button>}
        </Snapshots>
      )}
      <section>
        <Respellings script={script} act={act} say={say} />
        {training.log && latest && (
          <details>
            <summary>Log</summary>
            <pre>{training.log}</pre>
          </details>
        )}
      </section>
    </div>
  );
}

const CLOCKS = [
  { id: 0, label: 'Only when I ask' },
  { id: 15, label: 'Every 15 minutes' },
  { id: 60, label: 'Every hour' },
  { id: 180, label: 'Every 3 hours' },
];

function AutoSnapshots({ auto, setAuto }: { auto: number; setAuto: (minutes: number) => void }) {
  return (
    <Setting label="Snapshots" hint="So you can hear how the voice changes. For every voice, while this page is open.">
      <Choice bare label="Automatic snapshots" value={auto} onChange={setAuto} options={CLOCKS} />
    </Setting>
  );
}

function Respellings({ script, act, say }: { script: Script; act: Act; say: Say }) {
  const [saving, track] = useBusy();
  const [text, setText] = useState(() => respellingLines(script.pronunciations ?? {}));
  return (
    <details>
      <summary>Pronunciations</summary>
      <form
        className="form"
        onSubmit={(event) => {
          event.preventDefault();
          track(
            act(async () => {
              await api('/api/datasets/pronunciations', { name: script.id, entries: strictRespellings(text) });
              say('Saved. They are written into the next release.');
            }),
          );
        }}
      >
        <Text label="One word per line: word = how to say it" name="words" lines={4} value={text} onChange={setText} optional />
        <Button type="submit" busy={saving}>
          Save pronunciations
        </Button>
      </form>
    </details>
  );
}
