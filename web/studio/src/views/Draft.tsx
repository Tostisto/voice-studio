import { DownloadSimpleIcon, EyeIcon, ListNumbersIcon, UploadSimpleIcon, WaveformIcon } from '@phosphor-icons/react';
import { useState, type ReactNode } from 'react';
import { Button, FileButton } from '@shared/controls';
import { Sound } from '@shared/Sound';
import { useObjectUrl } from '@shared/useObjectUrl';
import { api, type Settings } from '../api';
import { textOf } from '../text';

const ONE_SHOT = 5000;

const NO_PREVIEW = { from: '', read: '' };

interface Props {
  panel: ReactNode;
  text: string;
  setText: (text: string) => void;
  settings: Settings;
  language: string;
  split: () => Promise<void>;
  run: (what: string, work: () => Promise<void>) => Promise<void>;
  busy: boolean;
}

export function Draft({ panel, text, setText, settings, language, split, run, busy }: Props) {
  const [spoken, setSpoken] = useState(NO_PREVIEW);
  const [url, setAudio] = useObjectUrl();
  const ready = !busy && Boolean(text.trim()) && Boolean(settings.voice);
  const long = text.length > ONE_SHOT;
  const source = JSON.stringify([text, settings.pronunciations, language]);
  const previewed = spoken.from === source && Boolean(spoken.read);

  return (
    <div className="stage column">
      {panel}
      <div className="toolbar">
        <FileButton single accept=".txt,.srt,text/plain" choose={([file]) => void file!.text().then((content) => setText(textOf(file!.name, content)))}>
          <UploadSimpleIcon aria-hidden /> Open .txt or .srt
        </FileButton>
        <Button
          quiet
          disabled={!text.trim()}
          onClick={() =>
            previewed
              ? setSpoken(NO_PREVIEW)
              : run('Reading the text…', async () => setSpoken({ from: source, read: (await api.spoken(text, settings.pronunciations, language)).text }))
          }
        >
          <EyeIcon aria-hidden /> {previewed ? 'Hide what will be read' : 'Show what will be read'}
        </Button>
        <small className="end">{text.length} characters</small>
      </div>
      <textarea
        className="script"
        lang={language}
        aria-label="Text to read"
        placeholder="Write or paste text. Every sentence can then be generated and replaced on its own."
        value={text}
        onChange={(event) => setText(event.target.value)}
      />
      {previewed && (
        <p className="spoken" lang={language} aria-label="What will be read">
          {spoken.read}
        </p>
      )}
      <footer className="transport">
        {url && (
          <div className="result">
            <Sound url={url} label="the voiceover" />
            <a className="button" href={url} download="voiceover.wav">
              <DownloadSimpleIcon aria-hidden /> WAV
            </a>
          </div>
        )}
        {long && <small>Over {ONE_SHOT} characters: edit sentence by sentence.</small>}
        <Button disabled={!ready} onClick={() => run('Saving the script…', split)}>
          <ListNumbersIcon aria-hidden /> Edit sentence by sentence
        </Button>
        <Button primary disabled={!ready || long} onClick={() => run('Generating…', async () => setAudio(await api.speech({ ...settings, text })))}>
          <WaveformIcon aria-hidden /> Generate
        </Button>
      </footer>
    </div>
  );
}
