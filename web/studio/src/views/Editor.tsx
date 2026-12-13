import { ArrowDownIcon, ArrowUpIcon, DotsThreeIcon, DownloadSimpleIcon, PlusIcon, StackIcon, TrashIcon } from '@phosphor-icons/react';
import { useEffect, useRef, useState, type ReactNode } from 'react';
import type { Fail } from '@shared/actions';
import { ask } from '@shared/ask';
import { Button, Choice, Popup } from '@shared/controls';
import { codeOf, languageName } from '@shared/languages';
import { Sound } from '@shared/Sound';
import { useObjectUrl } from '@shared/useObjectUrl';
import { voiceName } from '@shared/voices';
import { api, projectUrl, type Project, type Settings, type Voice } from '../api';
import { useProject, type Sentence } from '../useProject';
import { lineId, type Line } from './History';

interface Props {
  panel: ReactNode;
  project: Project;
  updated: string | undefined;
  voices: Voice[];
  settings: Settings;
  revision: number;
  run: (what: string, work: () => Promise<void>) => Promise<void>;
  busy: boolean;
  fail: Fail;
  renamed: () => void;
  remove: () => void;
  outline: (lines: Line[]) => void;
}

export function Editor({ panel, project, updated, voices, settings, revision, run, busy, fail, renamed, remove, outline }: Props) {
  const doc = useProject(project, settings, revision, fail);
  const { sync } = doc;
  useEffect(() => {
    if (updated) sync();
  }, [updated, sync]);
  const [joined, setJoined] = useObjectUrl();
  const stamp = JSON.stringify([doc.drafts, settings]);
  const [joinedFrom, setJoinedFrom] = useState('');
  const open = useRef(true);
  useEffect(() => {
    open.current = true;
    return () => {
      open.current = false;
    };
  }, []);
  const sentences = doc.drafts.map((d): Line => ({ key: d.key, text: d.text, voice: d.voice, ready: Boolean(doc.segment(d)?.ready) }));
  const done = sentences.filter((s) => s.ready).length;
  const lines = JSON.stringify(sentences);
  useEffect(() => outline(JSON.parse(lines) as Line[]), [lines, outline]);
  const [making, setMaking] = useState('');
  const take = (key: string) => {
    setMaking(key);
    setJoinedFrom('');
    return doc.take(key).finally(() => setMaking(''));
  };

  const generateMissing = async () => {
    const cleared = doc.drafts.findIndex((d) => doc.idOf(d.key) && !d.text.trim());
    if (cleared >= 0) throw new Error(`Sentence ${cleared + 1} is empty. Write it or remove it.`);
    const saved = await doc.save();
    const missing = doc.drafts.filter((d) => saved.segments.some((s) => !s.ready && s.id === doc.idOf(d.key)));
    for (const draft of missing) {
      if (!open.current) return;
      if (!doc.has(draft.key)) continue;
      await take(draft.key);
    }
  };
  const languageOf = (id: string) => voices.find((v) => v.id === (id || settings.voice))?.language ?? 'cs';
  const language = codeOf(languageOf(''));
  const speakers = [
    { id: '', label: 'Voice of the script' },
    ...voices
      .filter((v) => codeOf(v.language) === language || doc.drafts.some((d) => d.voice === v.id))
      .map((v) => ({
        id: v.id,
        label: codeOf(v.language) === language ? voiceName(v.displayName) : `${voiceName(v.displayName)} (${languageName(v.language)})`,
      })),
  ];

  const askToRemove = async () => {
    if (await ask({ question: `Delete ${doc.name}?`, what: 'Its text and audio are removed. This cannot be undone.', action: 'Delete' })) remove();
  };

  return (
    <div className="stage column">
      <div className="toolbar">
        <input
          className="title"
          aria-label="Script name"
          value={doc.name}
          maxLength={100}
          onChange={(event) => doc.setName(event.target.value)}
          onBlur={() => void doc.save().then(renamed).catch(fail)}
        />
        <small>
          {done} of {doc.drafts.length} ready
        </small>
        <Button quiet aria-label="Delete the script" disabled={busy} onClick={askToRemove}>
          <TrashIcon size={18} aria-hidden />
        </Button>
      </div>
      {panel}
      <ol className="sentences">
        {doc.drafts.map((draft, index) => (
          <SentenceRow
            key={draft.key}
            doc={doc}
            draft={draft}
            index={index}
            projectId={project.id}
            speakers={speakers}
            language={languageOf(draft.voice)}
            busy={busy}
            making={making === draft.key}
            generate={() => run(`Generating sentence ${index + 1}…`, () => take(draft.key))}
          />
        ))}
      </ol>
      <footer className="transport">
        {joined && joinedFrom === stamp && (
          <div className="result">
            <Sound url={joined} label="the voiceover" />
            <a className="button" href={joined} download="voiceover.wav">
              <DownloadSimpleIcon aria-hidden /> WAV
            </a>
            <a className="button" href={projectUrl(project.id, '/audio?format=m4a')} download="voiceover.m4a">
              <DownloadSimpleIcon aria-hidden /> M4A
            </a>
            <a className="button" href={projectUrl(project.id, '/subtitles')} download="voiceover.srt">
              <DownloadSimpleIcon aria-hidden /> Subtitles
            </a>
          </div>
        )}
        {done < doc.drafts.length && (
          <Button disabled={busy} onClick={() => run('Generating the missing sentences…', generateMissing)}>
            Generate missing
          </Button>
        )}
        <Button
          primary
          disabled={busy}
          onClick={() =>
            run('Generating and joining…', async () => {
              await generateMissing();
              if (!open.current) return;
              setJoined(await api.audio(project.id));
              setJoinedFrom(stamp);
            })
          }
        >
          <StackIcon aria-hidden /> Make the voiceover
        </Button>
      </footer>
    </div>
  );
}

interface RowProps {
  doc: ReturnType<typeof useProject>;
  draft: Sentence;
  index: number;
  projectId: string;
  speakers: { id: string; label: string }[];
  language: string;
  busy: boolean;
  making: boolean;
  generate: () => Promise<void>;
}

function SentenceRow({ doc, draft, index, projectId, speakers, language, busy, making, generate }: RowProps) {
  const segment = doc.segment(draft);
  const number = index + 1;
  return (
    <li id={lineId(draft.key)}>
      <span className="number">{number}</span>
      <textarea
        lang={language}
        rows={1}
        aria-label={`Sentence ${number}`}
        autoFocus={!draft.text}
        value={draft.text}
        onChange={(event) => doc.edit(draft.key, { text: event.target.value })}
        onBlur={doc.commit}
      />
      {making ? (
        <p className="lane-wait" data-making>
          Generating…
        </p>
      ) : segment?.ready ? (
        <Sound url={`${projectUrl(projectId, `/segments/${segment.id}/take`)}?v=${segment.version}`} label={`sentence ${number}`} height={40} />
      ) : (
        <small className="pending">{segment?.version ? 'Changed since the last take. Generate it again.' : 'No audio yet.'}</small>
      )}
      <div className="row sentence-tools">
        {draft.voice && <small>{speakers.find((s) => s.id === draft.voice)?.label ?? draft.voice}</small>}
        <Button quiet disabled={busy || !draft.text.trim()} onClick={generate}>
          {segment?.version ? 'Again' : 'Generate'}
        </Button>
        <Popup label={<DotsThreeIcon size={20} weight="bold" aria-hidden />} title={`More for sentence ${number}`} menu>
          <Choice
            bare
            label={`Voice of sentence ${number}`}
            value={draft.voice}
            options={speakers}
            onChange={(voice) => {
              doc.edit(draft.key, { voice });
              doc.commit();
            }}
          />
          <Button quiet disabled={index === 0} onClick={() => doc.move(index, index - 1)}>
            <ArrowUpIcon aria-hidden /> Move up
          </Button>
          <Button quiet disabled={index === doc.drafts.length - 1} onClick={() => doc.move(index, index + 1)}>
            <ArrowDownIcon aria-hidden /> Move down
          </Button>
          <Button quiet onClick={() => doc.add(index)}>
            <PlusIcon aria-hidden /> Add a sentence below
          </Button>
          <Button quiet disabled={doc.drafts.length === 1} onClick={() => doc.remove(draft.key)}>
            <TrashIcon aria-hidden /> Remove
          </Button>
        </Popup>
      </div>
    </li>
  );
}
