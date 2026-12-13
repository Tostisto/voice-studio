import { CaretDownIcon, CheckIcon, DownloadSimpleIcon, PlayIcon, StopIcon, XIcon } from '@phosphor-icons/react';
import { useEffect, useRef, useState } from 'react';
import { Button, Choice, Text } from '@shared/controls';
import { messageOf } from '@shared/format';
import { codeOf, languageName, languagesOf } from '@shared/languages';
import { appUrl } from '@shared/links';
import { phrasesIn } from '@shared/phrases';
import { TestPhrase } from '@shared/TestPhrase';
import { voiceName } from '@shared/voices';
import { api, type Download, type Settings, type Voice } from '../api';
import { FAVOURITES, voiceGroups } from '../text';

const DOWNLOAD_POLL_MS = 1000;

interface Props {
  voices: Voice[];
  refresh: () => void;
  settings: Settings;
  choose: (id: string) => void;
}

export function VoicePicker(props: Props) {
  const { voices, settings } = props;
  const dialog = useRef<HTMLDialogElement>(null);
  const [open, setOpen] = useState(false);
  const voice = voices.find((v) => v.id === settings.voice);
  return (
    <>
      <button
        type="button"
        className="voice-button"
        aria-haspopup="dialog"
        onClick={() => {
          props.refresh();
          setOpen(true);
          dialog.current!.showModal();
        }}
      >
        <small>Voice</small>
        <strong>{voice ? voiceName(voice.displayName) : settings.voice ? `${settings.voice} (not installed)` : 'No voice installed'}</strong>
        {voice && <small>{languageName(voice.language)}</small>}
        <CaretDownIcon aria-hidden />
      </button>
      <dialog ref={dialog} aria-label="Choose a voice" closedby="any" onClose={() => setOpen(false)}>
        {open && <Voices {...props} close={() => dialog.current!.close()} />}
      </dialog>
    </>
  );
}

function useDownloads(installed: () => void): [Download[], (id: string) => Promise<void>] {
  const [all, setAll] = useState<Download[]>([]);
  const waiting = all.some((d) => d.state === 'downloading');
  const ready = all.filter((d) => d.state === 'installed').length;
  useEffect(() => {
    const look = () => api.downloads().then(setAll, () => undefined);
    void look();
    if (!waiting) return;
    const timer = setInterval(() => void look(), DOWNLOAD_POLL_MS);
    return () => clearInterval(timer);
  }, [waiting]);
  useEffect(() => {
    if (ready) installed();
  }, [ready, installed]);
  const start = async (id: string) => {
    await api.download(id);
    setAll(await api.downloads());
  };
  return [all, start];
}

function usePreview(report: (problem: string) => void) {
  const [playing, setPlaying] = useState('');
  const audio = useRef<HTMLAudioElement | null>(null);
  const made = useRef(new Map<string, string>());
  const wanted = useRef('');

  const stop = () => {
    wanted.current = '';
    audio.current?.pause();
    setPlaying('');
  };
  useEffect(() => {
    const urls = made.current;
    return () => {
      wanted.current = '';
      audio.current?.pause();
      urls.forEach((url) => URL.revokeObjectURL(url));
    };
  }, []);

  const play = async (request: Settings & { text: string }) => {
    stop();
    report('');
    const key = JSON.stringify(request);
    wanted.current = key;
    try {
      const url = made.current.get(key) ?? URL.createObjectURL(await api.speech(request));
      made.current.set(key, url);
      if (wanted.current !== key) return;
      const next = new Audio(url);
      next.addEventListener('ended', () => setPlaying(''));
      audio.current = next;
      setPlaying(request.voice);
      await next.play();
    } catch (error) {
      if (wanted.current !== key) return;
      stop();
      report(messageOf(error));
    }
  };
  return { playing, play, stop };
}

function Voices({ voices, refresh, settings, choose, close }: Props & { close: () => void }) {
  const [language, setLanguage] = useState(() => codeOf(voices.find((v) => v.id === settings.voice)?.language ?? 'cs'));
  const phrases = phrasesIn(language);
  const [phrase, setPhrase] = useState(phrases[0]?.id ?? '');
  const spoken = voices.filter((v) => codeOf(v.language) === language);
  const [downloads, download] = useDownloads(refresh);
  const more = downloads.filter((d) => d.state !== 'installed' && d.languages.some((tag) => codeOf(tag) === language));
  const [problem, setProblem] = useState('');
  const { playing, play, stop } = usePreview(setProblem);
  const hear = (voice: string) => play({ ...settings, voice, text: phrase, parameters: voice === settings.voice ? settings.parameters : {} });

  return (
    <div className="picker">
      <div className="picker-head">
        <div className="row">
          <h2>Choose a voice</h2>
          <span className="end">
            <Button quiet aria-label="Close" onClick={close}>
              <XIcon aria-hidden />
            </Button>
          </span>
        </div>
        <Choice
          label="Language"
          value={language}
          options={languagesOf([...voices.map((v) => v.language), ...downloads.flatMap((d) => d.languages)])}
          onChange={(next) => {
            stop();
            setLanguage(next);
            setPhrase(phrasesIn(next)[0]?.id ?? '');
          }}
        />
        <div className="phrase">
          <Text
            label="They all say"
            name="phrase"
            lang={language}
            maxLength={300}
            placeholder={`Write a sentence in ${languageName(language)}`}
            value={phrase}
            onChange={setPhrase}
          />
          {phrases.length > 0 && (
            <TestPhrase
              phrases={phrases}
              text={phrase}
              choose={(id) => {
                stop();
                setPhrase(id);
              }}
            />
          )}
        </div>
        {problem && <p className="problem">{problem}</p>}
      </div>
      <div className="picker-body">
        {voiceGroups(spoken).map((group) => (
          <section key={group.title} aria-label={group.title}>
            <small>{group.title}</small>
            <ul className="voice-list">
              {group.voices.map((voice) => {
                const name = voiceName(voice.displayName);
                const chosen = voice.id === settings.voice;
                return (
                  <li key={voice.id} data-chosen={chosen || undefined}>
                    <Button
                      quiet
                      disabled={!phrase.trim()}
                      aria-label={`${playing === voice.id ? 'Stop' : 'Play'} ${name}`}
                      onClick={() => (playing === voice.id ? stop() : hear(voice.id))}
                    >
                      {playing === voice.id ? <StopIcon weight="fill" aria-hidden /> : <PlayIcon weight="fill" aria-hidden />}
                    </Button>
                    <button
                      type="button"
                      className="voice-pick"
                      aria-label={chosen ? `${name}, in use` : `Use ${name}`}
                      onClick={() => {
                        if (!chosen) choose(voice.id);
                        close();
                      }}
                    >
                      {name}
                      {FAVOURITES.includes(voice.id) && <small>Recommended</small>}
                      {chosen && <CheckIcon aria-hidden />}
                    </button>
                  </li>
                );
              })}
            </ul>
          </section>
        ))}
        {more.length > 0 && (
          <section aria-label="More to download">
            <small>More to download</small>
            <ul className="voice-list">
              {more.map((voice) => (
                <li key={voice.id} className="voice-more">
                  <span>
                    {voice.name} <small>{voice.state === 'failed' ? 'The download failed.' : `${voice.megabytes} MB, ${voice.license}`}</small>
                  </span>
                  {voice.state === 'downloading' ? (
                    <progress max={100} value={voice.percent} aria-label={`Downloading ${voice.name}`} />
                  ) : (
                    <Button
                      aria-label={`Download ${voice.name}`}
                      onClick={() => void download(voice.id).catch((error: unknown) => setProblem(messageOf(error)))}
                    >
                      <DownloadSimpleIcon aria-hidden /> {voice.state === 'failed' ? 'Try again' : 'Download'}
                    </Button>
                  )}
                </li>
              ))}
            </ul>
          </section>
        )}
        <small>
          Another voice: <a href={appUrl('trainer')}>train your own</a> or <a href={appUrl('lab')}>clone one</a>.
        </small>
      </div>
    </div>
  );
}
