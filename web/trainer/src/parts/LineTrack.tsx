import { DotsThreeIcon, RecordIcon, StopIcon, UploadSimpleIcon } from '@phosphor-icons/react';
import type { Act, Fail, Say } from '@shared/actions';
import { api } from '@shared/api';
import { ask } from '@shared/ask';
import { toWav } from '@shared/audio';
import { Button, FileButton, Popup } from '@shared/controls';
import { useSpaceToRecord } from '@shared/keys';
import { Level, Sound } from '@shared/Sound';
import { useRecorder } from '@shared/useRecorder';
import type { Script } from '../api';
import { CLIP_RATE, clipFile, heardIn, nextTodo, outcome, type Line } from '../logic';
import { Words } from './Words';

export function LineTrack(props: {
  script: Script;
  line: Line;
  version: number;
  changed: () => void;
  loading: boolean;
  store: (wav: Blob, index: number) => Promise<string[]>;
  takeFiles: (files: File[]) => void;
  recorded: (index: number) => void;
  skip: () => void;
  act: Act;
  say: Say;
  fail: Fail;
}) {
  const { script, line, act, say, fail } = props;
  const { index } = line;
  const recorder = useRecorder(async (audio) => {
    const problems = await props.store(await toWav([audio], CLIP_RATE), index);
    say(outcome('Saved', problems), problems.length > 0);
    if (!problems.length) props.recorded(index);
  }, fail);
  useSpaceToRecord(recorder.toggle);

  const has = script.recorded.includes(index);
  const kept = script.previous.includes(index);
  const url = has ? `/audio/datasets/${script.id}/${clipFile(index)}?take=${props.version}` : '';
  const problems = script.flagged?.[index];
  const heard = heardIn(problems);
  const change = (path: string, said: string, then?: () => void) =>
    act(async () => {
      await api(path, { dataset: script.id, index });
      then?.();
      say(said);
    });
  const edit = (text: string) =>
    api('/api/sentences/edit', { dataset: script.id, index, text }).then(
      () => act(async () => say('Text saved.')),
      (error: unknown) => {
        fail(error);
        throw error;
      },
    );
  const erase = async () => {
    const what = 'It is the copy kept when a recording was replaced or deleted. It cannot be brought back afterwards.';
    if (await ask({ question: 'Erase the earlier recording?', what, action: 'Erase' })) await change('/api/clips/erase', 'The earlier recording is erased.');
  };
  const next = nextTodo(script, index);
  return (
    <>
      <Words label={`Text of track ${index + 1}`} lang={script.language} value={line.text} save={edit} />
      {heard ? (
        <p className="problem">
          The recording seems to say: <span lang={script.language}>{heard}</span>{' '}
          <Button onClick={() => edit(heard).catch(() => undefined)}>Use these words</Button>
        </p>
      ) : (
        problems && <p className="problem">This recording is {problems.join(' and ')}.</p>
      )}
      {recorder.recording ? (
        <Level recorder={recorder} />
      ) : has ? (
        <Sound url={url} label={`track ${index + 1}`} />
      ) : (
        <p>{props.loading ? 'Reading the file…' : 'Read it aloud. Space starts and stops.'}</p>
      )}
      <div className="row">
        <Button primary={!has} busy={recorder.saving} onClick={recorder.toggle}>
          {recorder.recording ? <StopIcon weight="fill" aria-hidden /> : <RecordIcon weight="fill" aria-hidden />}
          {recorder.recording ? 'Stop' : has ? 'Record again' : 'Record'}
        </Button>
        <FileButton
          title="WAV, MP3, M4A or FLAC. Several files are joined in the order of their names."
          disabled={recorder.recording || props.loading}
          choose={props.takeFiles}
        >
          <UploadSimpleIcon aria-hidden /> {has ? 'Replace with a file' : 'Use a file'}
        </FileButton>
        {next !== null && next !== index && (
          <Button quiet onClick={props.skip}>
            Next empty
          </Button>
        )}
        {!recorder.recording && (
          <Popup menu label={<DotsThreeIcon size={20} weight="bold" aria-hidden />} title={`More for track ${index + 1}`}>
            {has && (
              <Button quiet onClick={() => change('/api/clips/delete', 'Recording deleted. It can be brought back.')}>
                Delete the recording
              </Button>
            )}
            {kept && (
              <Button quiet onClick={() => change('/api/clips/restore', 'The earlier recording is back.', props.changed)}>
                Bring back the earlier recording
              </Button>
            )}
            {kept && (
              <Button quiet onClick={erase}>
                Erase the earlier recording
              </Button>
            )}
            <Button quiet onClick={() => change('/api/sentences/remove', 'Track removed. You find it under Removed.')}>
              Remove the track
            </Button>
          </Popup>
        )}
      </div>
    </>
  );
}
