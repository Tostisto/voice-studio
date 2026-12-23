import { useEffect, useRef, useState, type DragEvent, type KeyboardEvent } from 'react';
import type { Act, Fail, Say } from '@shared/actions';
import { api } from '@shared/api';
import { ask } from '@shared/ask';
import { toWav } from '@shared/audio';
import { Button, Choice, useBusy } from '@shared/controls';
import { duration, inOrder, messageOf } from '@shared/format';
import { useRemembered } from '@shared/remember';
import type { Script } from '../api';
import { checkLength, CLIP_RATE, linesOf, matching, nextTodo, outcome, removedOf, type Line } from '../logic';
import { AddTracks } from '../parts/AddTracks';
import { Coverage, MicrophoneTest } from '../parts/Booth';
import { LineTrack } from '../parts/LineTrack';
import { TrackRow } from '../parts/TrackRow';
import { Uploads } from '../parts/Uploads';
import { usePieces } from '../usePieces';

interface Props {
  script: Script;
  act: Act;
  say: Say;
  fail: Fail;
  refresh: () => Promise<void>;
}

type Filter = 'all' | 'todo' | 'check' | 'removed';

const FILTERS: [Filter, string][] = [
  ['all', 'All'],
  ['todo', 'To record'],
  ['check', 'To check'],
  ['removed', 'Removed'],
];
const FIND_FROM = 20;
const PAGE = 'page';
const LINE = 'line-';
const lineId = (index: number) => `${LINE}${index}`;
const lineIndex = (id: string) => Number(id.slice(LINE.length));

export function RecordView({ script, act, say, fail, refresh }: Props) {
  const [pieces, loadPieces] = usePieces(script, fail);
  const [filter, setFilter] = useRemembered<Filter>(`filter ${script.id}`, 'all', sessionStorage);
  const [chosen, setChosen] = useRemembered(`track ${script.id}`, () => lineId(nextTodo(script) ?? 0), sessionStorage);
  const [versions, setVersions] = useState<Record<number, number>>({});
  const [wanted, setWanted] = useState('');
  const [loading, trackFile] = useBusy();
  const [sending, setSending] = useState('');
  const [over, setOver] = useState<string | null>(null);
  const list = useRef<HTMLDivElement>(null);

  const before = useRef(chosen);
  useEffect(() => {
    const row = list.current?.querySelector<HTMLElement>(`[data-track="${chosen}"]`);
    row?.scrollIntoView({ block: 'nearest' });
    if (before.current !== chosen && document.activeElement === document.body) row?.focus({ preventScroll: true });
    before.current = chosen;
  }, [chosen]);

  const lines = linesOf(script);
  const removed = removedOf(script);
  const flagged = script.flagged ?? {};
  const recorded = new Set(script.recorded);
  const counts = {
    all: lines.length,
    todo: lines.filter((line) => !recorded.has(line.index)).length,
    check: lines.filter((line) => flagged[line.index]).length,
    removed: removed.length,
  };
  const view = counts[filter] ? filter : 'all';
  const searchable = counts.all > FIND_FROM && view !== 'removed';
  const inView = ({ index }: Line) => view === 'all' || (view === 'todo' ? !recorded.has(index) : Boolean(flagged[index]));
  const hits = new Set(matching(lines, searchable ? wanted : '').filter(inView));
  const shown = lines.filter((line) => lineId(line.index) === chosen || hits.has(line));
  const unfinished = script.import?.tracks.filter((track) => track.status !== 'done') ?? [];
  const uploaded = pieces.length > 0 || unfinished.length > 0;

  const changed = (index: number) => setVersions((all) => ({ ...all, [index]: (all[index] ?? 0) + 1 }));

  async function store(wav: Blob, index: number) {
    const { problems } = await api<{ problems: string[] }>(`/api/clips?dataset=${script.id}&index=${index}`, wav);
    changed(index);
    await refresh();
    return problems;
  }

  async function storeFiles(files: File[], index: number) {
    const wav = await toWav(inOrder(files), CLIP_RATE, checkLength).catch((error: unknown) => {
      if (error instanceof DOMException) throw new Error('That is not audio this browser can read. Use WAV, MP3, M4A or FLAC.');
      throw error;
    });
    const problems = await store(wav, index);
    const what = files.length > 1 ? `${files.length} files joined and saved` : 'File saved';
    say(outcome(what, problems), problems.length > 0);
  }

  const takeFiles = (files: File[], index: number) => trackFile(storeFiles(files, index).catch(fail));

  async function upload(files: File[]) {
    const refused: string[] = [];
    for (const [index, file] of inOrder(files).entries()) {
      setSending(files.length > 1 ? `Sending ${index + 1} of ${files.length}` : 'Sending');
      try {
        await api(`/api/imports/upload?${new URLSearchParams({ dataset: script.id, file: file.name })}`, file);
      } catch (error) {
        refused.push(`${file.name}: ${messageOf(error)}`);
      }
    }
    setSending('');
    say(refused.length ? `Not received: ${refused.join(' ')}` : 'Received. The words are being written down.', refused.length > 0);
    await refresh();
  }

  async function add(text: string) {
    const first = script.sentences.length;
    let added = false;
    await act(
      () => api('/api/datasets/add', { name: script.id, text }),
      () => {
        added = true;
        setFilter('all');
        setChosen(lineId(first));
      },
    );
    return added;
  }

  const openTodo = (after?: number) => setChosen(lineId(nextTodo(script, after) ?? after ?? 0));

  function openAfter(index: number) {
    if (list.current?.querySelector('textarea:focus')) return;
    const later = lines.filter((line) => line.index > index);
    const following = recorded.has(index) ? later[0]?.index : nextTodo(script, index);
    const next = view === 'check' ? later.find((line) => flagged[line.index])?.index : following;
    if (typeof next === 'number') setChosen((now) => (now === lineId(index) ? lineId(next) : now));
  }

  const target = (event: DragEvent): string => {
    const id = (event.target as Element).closest<HTMLElement>(`[data-track^="${LINE}"]`)?.dataset.track;
    if (!id) return PAGE;
    const free = event.dataTransfer.items.length <= 1 && !recorded.has(lineIndex(id));
    return id === chosen || free ? id : PAGE;
  };
  const drop = (event: DragEvent) => {
    event.preventDefault();
    const files = [...event.dataTransfer.files];
    const id = target(event);
    setOver(null);
    if (files.length === 0) return;
    if (id === PAGE) {
      void upload(files);
      return;
    }
    if (document.activeElement instanceof HTMLElement) document.activeElement.blur();
    setChosen(id);
    takeFiles(files, lineIndex(id));
  };
  const arrows = (event: KeyboardEvent) => {
    if ((event.key !== 'ArrowDown' && event.key !== 'ArrowUp') || (event.target as Element).closest('textarea, input, select')) return;
    event.preventDefault();
    const ids = [...list.current!.querySelectorAll<HTMLElement>('[data-track]')].map((row) => row.dataset.track!);
    const next = ids[ids.indexOf(chosen) + (event.key === 'ArrowDown' ? 1 : -1)];
    if (next) setChosen(next);
  };

  return (
    <div
      className="tracks"
      data-over={over === PAGE || undefined}
      onDragOver={(event) => {
        event.preventDefault();
        setOver(target(event));
      }}
      onDragLeave={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node)) setOver(null);
      }}
      onDrop={drop}
    >
      <div className="scroll" ref={list} role="presentation" onKeyDown={arrows} tabIndex={-1}>
        {uploaded && (
          <Uploads
            script={script}
            tracks={unfinished}
            pieces={pieces}
            load={loadPieces}
            chosen={chosen}
            open={setChosen}
            finished={openTodo}
            act={act}
            say={say}
            fail={fail}
            refresh={refresh}
          />
        )}
        {counts.all + counts.removed > 0 && (
          <div className="row">
            <h3>
              {counts.all - counts.todo} of {counts.all} recorded, {duration(script.seconds)}
            </h3>
            <Choice
              bare
              label="Show"
              value={view}
              onChange={setFilter}
              options={FILTERS.filter(([id]) => id === 'all' || counts[id] > 0).map(([id, label]) => ({ id, label: `${label} (${counts[id]})` }))}
            />
            {searchable && (
              <input
                type="search"
                className="find"
                aria-label="Find a sentence by its words or number"
                placeholder="Find words or a number"
                value={wanted}
                onChange={(event) => setWanted(event.target.value)}
              />
            )}
          </div>
        )}
        <ul>
          {view === 'removed'
            ? removed.map((line) => (
                <li key={line.index} className="row">
                  <span lang={script.language}>{line.text}</span>
                  <Removed script={script} index={line.index} act={act} say={say} />
                </li>
              ))
            : shown.map((line) => {
                const id = lineId(line.index);
                const seconds = script.lengths[line.index];
                const length = seconds === undefined ? 'Not recorded' : duration(seconds);
                return (
                  <li key={id} tabIndex={-1} data-track={id} data-open={id === chosen || undefined} data-over={over === id || undefined}>
                    {id === chosen ? (
                      <LineTrack
                        script={script}
                        line={line}
                        version={versions[line.index] ?? 0}
                        changed={() => changed(line.index)}
                        loading={loading}
                        store={store}
                        takeFiles={(files) => takeFiles(files, line.index)}
                        recorded={openAfter}
                        skip={() => openTodo(line.index)}
                        act={act}
                        say={say}
                        fail={fail}
                      />
                    ) : (
                      <TrackRow
                        id={id}
                        number={String(line.index + 1)}
                        text={line.text}
                        lang={script.language}
                        note={flagged[line.index] ? `Check it, ${length}` : length}
                        open={setChosen}
                      />
                    )}
                  </li>
                );
              })}
        </ul>
        {searchable && hits.size === 0 && <p>No sentence has that. Try fewer words.</p>}
        {counts.all === 0 && !uploaded && (
          <p>Write or paste text below, then read each sentence aloud. If you already have recordings, drop them here and their words are written down.</p>
        )}
        {counts.all > 0 && (
          <>
            <MicrophoneTest fail={fail} />
            <Coverage script={script} />
          </>
        )}
      </div>
      <AddTracks script={script.id} lang={script.language} speaker={script.speaker} sending={sending} add={add} upload={(files) => void upload(files)} />
    </div>
  );
}

function Removed({ script, index, act, say }: { script: Script; index: number; act: Act; say: Say }) {
  const send = (what: string, said: string) =>
    act(async () => {
      await api(`/api/sentences/${what}`, { dataset: script.id, index });
      say(said);
    });
  const erase = async () => {
    const what = 'Its text and every recording of it are deleted. This cannot be undone.';
    if (await ask({ question: 'Erase this track?', what, action: 'Erase' })) await send('erase', 'The track is erased.');
  };
  return (
    <span className="row end">
      <Button onClick={() => send('return', 'The track is back.')}>Put back</Button>
      <Button quiet onClick={erase}>
        Erase
      </Button>
    </span>
  );
}
