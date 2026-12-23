import type { Act, Say } from '@shared/actions';
import { api } from '@shared/api';
import { Button, Choice, Consent, FileButton, NameField, Text, useBusy } from '@shared/controls';
import { textField } from '@shared/format';
import { useRemembered } from '@shared/remember';
import type { Language } from '../api';

export function NewScript(props: { languages: Language[]; act: Act; say: Say; choose: (id: string) => void; close: () => void; canCancel: boolean }) {
  const { languages, act, say, choose, close, canCancel } = props;
  const [creating, track] = useBusy();
  const [chosen, setChosen] = useRemembered('new-language', languages[0]!.id, sessionStorage);
  const language = languages.find((known) => known.id === chosen) ?? languages[0]!;
  const [text, setText] = useRemembered('new-script', '', sessionStorage);
  return (
    <form
      className="scroll"
      onSubmit={(event) => {
        event.preventDefault();
        const data = new FormData(event.currentTarget);
        const name = textField(data, 'name');
        track(
          act(
            async () => {
              await api('/api/datasets', {
                name,
                speaker: data.get('speaker'),
                text,
                language: language.id,
                consent: data.get('consent') === 'yes',
              });
              setText('');
              say('Voice created.');
            },
            () => choose(name),
          ),
        );
      }}
    >
      <div className="form centred">
        <h2>New voice</h2>
        <NameField />
        <Text label="Who is speaking?" name="speaker" />
        <Choice label="Language" value={language.id} options={languages} onChange={setChosen} />
        {language.missing && <small>You can record now. Before training, {language.missing}.</small>}
        <Consent>The speaker agreed that their recordings, made here or uploaded, are used to train a voice.</Consent>
        <Text
          label="What they will read"
          hint="Leave it empty if you already have recordings: upload them next and their words are written down."
          name="text"
          lines={10}
          lang={language.id}
          value={text}
          onChange={setText}
          optional
        />
        <div className="row">
          <Button
            onClick={() =>
              void fetch(`/starter.${language.id}.txt`)
                .then((r) => r.text())
                .then(setText)
            }
          >
            Use the starter script
          </Button>
          <FileButton single accept=".txt,text/plain" choose={([file]) => void file!.text().then(setText)}>
            Open a text file
          </FileButton>
        </div>
        <div className="row">
          <Button primary type="submit" busy={creating}>
            Create voice
          </Button>
          {canCancel && <Button onClick={close}>Cancel</Button>}
        </div>
      </div>
    </form>
  );
}
