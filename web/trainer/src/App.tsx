import { PlusIcon, TrashIcon } from '@phosphor-icons/react';
import { useEffect } from 'react';
import { api, working } from '@shared/api';
import { askForVoice } from '@shared/ask';
import { Button } from '@shared/controls';
import { Frame, Head, Loading, RailList, Sidebar, type Entry } from '@shared/Frame';
import { read, usePlace, useRemembered, write } from '@shared/remember';
import { useServer } from '@shared/useServer';
import type { Model, Script, State } from './api';
import { linesOf, modelName, snapshotClock, unchanged } from './logic';
import { NewScript } from './parts/NewScript';
import { ListeningView } from './views/ListeningView';
import { ModelView } from './views/ModelView';
import { RecordView } from './views/RecordView';
import { TrainView } from './views/TrainView';

const CLOCK_KEY = 'snapshot-clock';
const isBusy = (state: State) => state.training.running || state.rounds.some(working);

export function App() {
  const { state, notice, say, fail, act, refresh } = useServer<State>(isBusy, unchanged);
  const [place, go] = usePlace({ view: 'record', script: '', model: '' });
  const [auto, setAuto] = useRemembered('auto-snapshot', 0);
  const script = state?.datasets.find((d) => d.id === place.script) ?? state?.datasets[0];
  const model = state?.models.find((m) => m.id === place.model) ?? state?.models[0];
  const view = viewOf(place.view, script, model);

  useEffect(() => {
    if (!state) return;
    const { since, due } = snapshotClock(read<number>(localStorage, CLOCK_KEY) ?? Date.now(), Date.now(), state.training, auto);
    write(localStorage, CLOCK_KEY, since);
    if (due) void act(() => api('/api/train/snapshot', {}));
  }, [state, auto, act]);

  const frame = { name: 'Voice Trainer', notice };
  if (!state) {
    return (
      <Frame {...frame}>
        <Loading />
      </Frame>
    );
  }

  const remove = async (name: string) => {
    if (!(await askForVoice(name, 'The recordings, every snapshot and the voice installed in Voice Studio are removed.'))) return;
    await act(async () => {
      await api('/api/datasets/delete', { name });
      say(`${name} is deleted.`);
    });
  };
  return (
    <Frame {...frame}>
      <div className="split">
        <Sidebar label="Voices">
          <RailList
            label="Your voices"
            items={state.datasets.map((d) => scriptEntry(d, state.training))}
            selected={view === 'record' || view === 'train' ? script!.id : ''}
            choose={(id) => go({ view: view === 'train' ? 'train' : 'record', script: id })}
          >
            <Button quiet onClick={() => go({ view: 'new' })}>
              <PlusIcon aria-hidden /> New voice
            </Button>
          </RailList>
          {state.models.length > 0 && (
            <RailList
              label="In Voice Studio"
              items={state.models.map(modelEntry)}
              selected={view === 'models' ? model!.id : ''}
              choose={(id) => go({ view: 'models', model: id })}
            >
              <Button quiet onClick={() => go({ view: 'compare' })}>
                Compare them blind
              </Button>
            </RailList>
          )}
        </Sidebar>
        <main className="split-main">
          {view === 'new' && (
            <NewScript
              languages={state.languages}
              act={act}
              say={say}
              canCancel={Boolean(script)}
              choose={(id) => go({ view: 'record', script: id })}
              close={() => go({ view: 'record' })}
            />
          )}
          {view === 'compare' && (
            <>
              <Head title="Compare voices blind" />
              <div className="scroll">
                <ListeningView installed={state.models.map((m) => m.id)} fail={fail} />
              </div>
            </>
          )}
          {view === 'models' && model && <ModelView key={model.id} model={model} act={act} say={say} fail={fail} />}
          {(view === 'record' || view === 'train') && script && (
            <>
              <Head title={script.id} note={script.speaker === script.id ? undefined : script.speaker}>
                <div className="switch" role="radiogroup" aria-label="Show">
                  {(['record', 'train'] as const).map((id) => (
                    <label key={id}>
                      <input
                        type="radio"
                        name="view"
                        checked={view === id}
                        onChange={() => {
                          go({ view: id });
                          say('');
                        }}
                      />
                      {id === 'record' ? 'Recordings' : 'Training'}
                    </label>
                  ))}
                </div>
                <Button quiet aria-label={`Delete the voice ${script.id}`} onClick={() => remove(script.id)}>
                  <TrashIcon size={18} aria-hidden />
                </Button>
              </Head>
              {view === 'record' ? (
                <RecordView key={script.id} script={script} act={act} say={say} fail={fail} refresh={refresh} />
              ) : (
                <TrainView
                  key={script.id}
                  state={state}
                  script={script}
                  act={act}
                  say={say}
                  auto={auto}
                  setAuto={setAuto}
                  record={() => go({ view: 'record' })}
                />
              )}
            </>
          )}
        </main>
      </div>
    </Frame>
  );
}

function viewOf(asked: string, script?: Script, model?: Model) {
  if (asked === 'compare') return 'compare';
  if (asked === 'models' && model) return 'models';
  if (asked === 'new' || !script) return 'new';
  return asked === 'train' ? 'train' : 'record';
}

function scriptEntry(script: Script, training: State['training']): Entry {
  const live = training.running && training.name === script.id;
  return { id: script.id, title: script.id, live, note: live ? 'Training now' : `${script.recorded.length} of ${linesOf(script).length} recorded` };
}

const modelEntry = (model: Model): Entry => ({ id: model.id, title: modelName(model), note: model.trained ? 'Trained here' : 'Downloaded' });
