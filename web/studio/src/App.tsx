import { useCallback, useEffect, useRef, useState } from 'react';
import { Frame, Loading } from '@shared/Frame';
import { messageOf } from '@shared/format';
import { codeOf } from '@shared/languages';
import { read, useRemembered, write } from '@shared/remember';
import { voiceName } from '@shared/voices';
import { api, type Project, type Settings, type Summary, type Voice } from './api';
import { byPreference, nameFor } from './text';
import { settled } from './useProject';
import { Draft } from './views/Draft';
import { Editor } from './views/Editor';
import { History, type Line } from './views/History';
import { SettingsPanel } from './views/Settings';

const SAMPLES: Record<string, string> = {
  cs: 'Dobrý den. Vstupenka stojí 250 Kč a sleva je 15 %.',
  en: 'Hello. The ticket costs $250 and there is a 15% discount.',
};

const START: Settings = { voice: '', speed: 1, pause: 0.25, pronunciations: {}, parameters: {} };

const SETTINGS_KEY = 'studio.settings';
const PROJECT_KEY = 'studio.project';
const RETRY_MS = 2000;
const LOOK_MS = 3000;
const SILENT = { text: '', bad: false };

const remembered = (): Settings => ({
  ...START,
  ...read<Partial<Settings>>(localStorage, SETTINGS_KEY),
});

export function App() {
  const [voices, setVoices] = useState<Voice[] | null>(null);
  const [projects, setProjects] = useState<Summary[]>([]);
  const [project, setProject] = useState<Project | null>(null);
  const [settings, setSettings] = useState<Settings>(remembered);
  const [lines, setLines] = useState<Line[]>([]);
  const [revision, setRevision] = useState(0);
  const [text, setText] = useRemembered('studio.text', SAMPLES.cs!);
  const [status, setStatus] = useState(SILENT);
  const [busy, setBusy] = useState(false);
  const working = useRef(false);
  const [opening, setOpening] = useState(false);
  const choice = useRef(0);
  const started = useRef(false);

  const fail = useCallback((error: unknown) => setStatus({ text: messageOf(error), bad: true }), []);
  const look = useCallback(async () => {
    const found = byPreference(await api.voices());
    setVoices(found);
    return found;
  }, []);
  const refresh = useCallback(() => void look().catch(() => undefined), [look]);
  const list = () => api.projects().then(setProjects).catch(fail);

  const run = async (what: string, work: () => Promise<void>) => {
    if (working.current) return;
    working.current = true;
    setBusy(true);
    setStatus({ text: what, bad: false });
    try {
      await work();
      setStatus(SILENT);
    } catch (error) {
      fail(error);
    } finally {
      working.current = false;
      setBusy(false);
    }
  };

  const show = useCallback((next: Project) => {
    setSettings({
      voice: next.voice,
      speed: next.speed,
      pause: next.pause,
      pronunciations: next.pronunciations,
      parameters: next.parameters ?? {},
    });
    setLines([]);
    setProject(next);
    write(localStorage, PROJECT_KEY, next.id);
  }, []);

  const close = useCallback(() => {
    choice.current++;
    setOpening(false);
    setProject(null);
    setSettings(remembered());
    write(localStorage, PROJECT_KEY, null);
  }, []);

  const open = useCallback(
    async (id: string) => {
      const chosen = ++choice.current;
      setOpening(true);
      try {
        await settled();
        const found = await api.project(id);
        if (chosen !== choice.current) return;
        show(found);
        setOpening(false);
      } catch (error) {
        if (chosen !== choice.current) return;
        if (project) close();
        else setOpening(false);
        throw error;
      }
    },
    [project, show, close],
  );

  useEffect(() => {
    if (started.current) return;
    started.current = true;
    const wanted = new URLSearchParams(location.search).get('voice');
    const start = async () => {
      history.replaceState(null, '', location.pathname);
      const found = await look();
      const sent = found.find((v) => v.id === wanted);
      setSettings((now) => (found.some((v) => v.id === now.voice) ? now : { ...now, voice: found[0]?.id ?? '' }));
      const all = await api.projects();
      setProjects(all);
      setStatus(SILENT);
      if (sent) {
        close();
        setSettings((now) => ({ ...now, voice: sent.id, parameters: {} }));
        setStatus({ text: `${voiceName(sent.displayName)} is chosen. Write something and generate it.`, bad: false });
        return;
      }
      if (wanted) setStatus({ text: `The voice ${wanted} is not here yet. Choose another, or install it again.`, bad: true });
      const last = read<string>(localStorage, PROJECT_KEY);
      if (all.some((p) => p.id === last)) await open(last!).catch(fail);
    };
    const attempt = () =>
      void start().catch((error: unknown) => {
        fail(error);
        setTimeout(attempt, RETRY_MS);
      });
    attempt();
  }, [open, close, look, fail]);

  useEffect(() => {
    window.addEventListener('focus', refresh);
    return () => window.removeEventListener('focus', refresh);
  }, [refresh]);

  useEffect(() => {
    const timer = setInterval(() => {
      if (!document.hidden) api.projects().then(setProjects, () => undefined);
    }, LOOK_MS);
    return () => clearInterval(timer);
  }, []);

  useEffect(() => {
    if (!project && settings.voice) write(localStorage, SETTINGS_KEY, settings);
  }, [project, settings]);

  const notice = status.text
    ? { ...status, dismiss: () => setStatus(SILENT) }
    : voices?.length === 0
      ? { text: 'No voice is installed. Choose a voice to download one.', bad: true }
      : null;
  const language = voices?.find((v) => v.id === settings.voice)?.language ?? 'cs';
  const change = (next: Partial<Settings>) => {
    const spoken = voices?.find((v) => v.id === next.voice)?.language;
    if (spoken && Object.values(SAMPLES).includes(text)) setText(SAMPLES[codeOf(spoken)] ?? text);
    setSettings((now) => ({ ...now, ...next }));
  };
  const panel = voices && (
    <SettingsPanel
      key={`settings ${project?.id ?? ''}`}
      voices={voices}
      refresh={refresh}
      settings={settings}
      pauses={Boolean(project)}
      mixed={Boolean(project) && lines.some((line) => line.voice)}
      text={project ? lines.map((line) => line.text).join(' ') : text}
      change={change}
      commit={() => setRevision((n) => n + 1)}
    />
  );
  return (
    <Frame name="Voice Studio" notice={notice}>
      {!voices ? (
        <Loading />
      ) : (
        <div className="split">
          <History scripts={projects} selected={project?.id ?? ''} lines={lines} open={(id) => void open(id).catch(fail)} create={close} />
          <main className="split-main">
            {opening ? (
              <Loading />
            ) : project ? (
              <Editor
                key={project.id}
                panel={panel}
                project={project}
                updated={projects.find((p) => p.id === project.id)?.updated}
                voices={voices}
                settings={settings}
                revision={revision}
                run={run}
                busy={busy}
                fail={fail}
                renamed={() => void list()}
                outline={setLines}
                remove={() =>
                  void run('Deleting…', async () => {
                    const chosen = choice.current;
                    await settled();
                    await api.remove(project.id);
                    if (chosen === choice.current) close();
                    await list();
                  })
                }
              />
            ) : (
              <Draft
                panel={panel}
                text={text}
                setText={setText}
                settings={settings}
                language={language}
                busy={busy}
                run={run}
                split={async () => {
                  show(await api.create({ ...settings, name: nameFor(text), text }));
                  await list();
                }}
              />
            )}
          </main>
        </div>
      )}
    </Frame>
  );
}
