import { RecordIcon, StopIcon, UploadSimpleIcon, XIcon } from '@phosphor-icons/react';
import { useCallback, useEffect, useRef, useState, type SubmitEvent } from 'react';
import type { Act, Say } from '@shared/actions';
import { api } from '@shared/api';
import { Button, Consent, FileButton, NameField, Text, useBusy } from '@shared/controls';
import { duration, messageOf, textField } from '@shared/format';
import { useRecorder } from '@shared/useRecorder';
import { Level, Sound } from '@shared/Sound';
import { LONGEST, SHORTEST, useSample } from '../useSample';

interface Props {
  act: Act;
  say: Say;
  done: (name: string) => void;
  close: () => void;
}

export function NewVoice({ act, say, done, close }: Props) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [problem, setProblem] = useState('');
  const fail = useCallback((error: unknown) => setProblem(messageOf(error)), []);
  useEffect(() => dialog.current!.showModal(), []);
  const { parts, sample, seconds, reading, add, remove } = useSample(fail);
  const recorded = useRef(0);
  const addParts = (files: { name: string; audio: Blob }[]) => {
    setProblem('');
    return add(files);
  };
  const addFiles = (files: File[]) => void addParts(files.map((file) => ({ name: file.name, audio: file })));
  const [saving, track] = useBusy();
  const recorder = useRecorder((audio) => addParts([{ name: `Recording ${++recorded.current}`, audio }]), fail);
  const pending = reading || recorder.recording || recorder.saving || (parts.length > 0 && !sample);
  const wrong =
    seconds > LONGEST
      ? `That is ${duration(seconds)} together and a sample can be ${duration(LONGEST)}. Remove a recording.`
      : seconds > 0 && seconds < SHORTEST
        ? `That is too short. Add more, at least ${SHORTEST} seconds together.`
        : '';

  const save = async (audio: Blob, name: string, speaker: string) => {
    try {
      await api(`/api/voices?${new URLSearchParams({ name, speaker, consent: 'yes' })}`, audio);
    } catch (error) {
      fail(error);
      return;
    }
    await act(
      async () => say('Voice saved.'),
      () => done(name),
    );
  };

  const submit = (event: SubmitEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (!sample) {
      setProblem('Record or add a sample first.');
      return;
    }
    if (wrong) return;
    setProblem('');
    const data = new FormData(event.currentTarget);
    track(save(sample.audio, textField(data, 'name'), textField(data, 'speaker')));
  };

  return (
    <dialog
      ref={dialog}
      aria-labelledby="new-voice"
      onCancel={(event) => event.target === dialog.current && (parts.length > 0 || pending) && event.preventDefault()}
      onClose={close}
      onDragOver={(event) => event.preventDefault()}
      onDrop={(event) => {
        event.preventDefault();
        addFiles([...event.dataTransfer.files]);
      }}
    >
      <form className="form" onSubmit={submit}>
        <h2 id="new-voice">Add a voice</h2>
        <p className="hint">10 to 30 seconds of clear speech from one person. Several recordings are joined into one.</p>
        <div className="row">
          <Button busy={recorder.saving} onClick={recorder.toggle}>
            {recorder.recording ? <StopIcon weight="fill" aria-hidden /> : <RecordIcon weight="fill" aria-hidden />}
            {recorder.recording ? 'Stop' : parts.length ? 'Record another' : 'Record a sample'}
          </Button>
          <FileButton disabled={recorder.recording} choose={addFiles}>
            <UploadSimpleIcon aria-hidden /> {reading ? 'Reading…' : 'Add files'}
          </FileButton>
        </div>
        {parts.length > 0 && (
          <ul className="parts" aria-label="Recordings in this sample">
            {parts.map((part) => (
              <li key={part.id}>
                <span>{part.name}</span>
                <small>{duration(part.seconds)}</small>
                <Button quiet aria-label={`Remove ${part.name}`} onClick={() => remove(part.id)}>
                  <XIcon aria-hidden />
                </Button>
              </li>
            ))}
          </ul>
        )}
        {recorder.recording ? <Level recorder={recorder} /> : sample && <Sound url={sample.url} label="the new sample" />}
        <NameField />
        <Text label="Whose voice is it?" name="speaker" />
        <Consent>This is my voice, or its owner agreed to it being cloned.</Consent>
        {(wrong || problem) && (
          <p className="problem" role="alert">
            {wrong || problem}
          </p>
        )}
        <div className="row">
          <Button primary type="submit" busy={saving} disabled={pending}>
            Save voice
          </Button>
          <Button onClick={() => dialog.current!.close()}>Cancel</Button>
        </div>
      </form>
    </dialog>
  );
}
