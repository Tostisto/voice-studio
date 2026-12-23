import { TextTIcon, UploadSimpleIcon } from '@phosphor-icons/react';
import { Composer } from '@shared/Composer';
import { FileButton, useBusy } from '@shared/controls';
import { useRemembered } from '@shared/remember';

export function AddTracks(props: {
  script: string;
  lang: string;
  speaker: string;
  sending: string;
  add: (text: string) => Promise<boolean>;
  upload: (files: File[]) => void;
}) {
  const [text, setText] = useRemembered(`adding ${props.script}`, '', sessionStorage);
  const [adding, track] = useBusy();
  return (
    <div className="column dock">
      <Composer
        label="Text to add"
        lang={props.lang}
        placeholder="Write or paste text. Every sentence becomes a track."
        value={text}
        onChange={setText}
        action="Add text"
        busy={adding}
        submit={() => track(props.add(text).then((added) => added && setText((now) => (now === text ? '' : now))))}
      >
        <FileButton disabled={Boolean(props.sending)} choose={props.upload} title={`WAV, MP3, M4A or FLAC, with only ${props.speaker} speaking.`}>
          <UploadSimpleIcon aria-hidden /> {props.sending || 'Upload recordings'}
        </FileButton>
        <FileButton accept=".txt,text/plain" choose={(files) => void Promise.all(files.map((file) => file.text())).then((all) => setText(all.join('\n')))}>
          <TextTIcon aria-hidden /> Open a text file
        </FileButton>
      </Composer>
    </div>
  );
}
