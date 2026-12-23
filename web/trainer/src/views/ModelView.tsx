import { useState } from 'react';
import type { Act, Fail, Say } from '@shared/actions';
import { api, audioFrom } from '@shared/api';
import { Button, Range, Text, useBusy } from '@shared/controls';
import { Head } from '@shared/Frame';
import { OpenInStudio } from '@shared/links';
import { codeOf } from '@shared/languages';
import { phrasesIn } from '@shared/phrases';
import { respellingLines, strictRespellings } from '@shared/respellings';
import { Sound } from '@shared/Sound';
import { TestPhrase } from '@shared/TestPhrase';
import { useObjectUrl } from '@shared/useObjectUrl';
import type { Model } from '../api';
import { modelName } from '../logic';

interface Props {
  model: Model;
  act: Act;
  say: Say;
  fail: Fail;
}

const LOOSENESS = { min: 0, max: 1.2, step: 0.01, show: (value: number) => value.toFixed(2) };

export function ModelView({ model, act, say, fail }: Props) {
  const [variety, setVariety] = useState(model.variety);
  const [rhythm, setRhythm] = useState(model.rhythm);
  const [words, setWords] = useState(() => respellingLines(model.pronunciations));
  const phrases = phrasesIn(model.id);
  const [text, setText] = useState(phrases[0]?.id ?? '');
  const [heard, setHeard] = useObjectUrl();
  const [listening, listen] = useBusy();
  const [saving, save] = useBusy();

  const tuning = () => ({ id: model.id, variety, rhythm, pronunciations: strictRespellings(words) });
  const hear = async () => setHeard(await audioFrom('/api/models/speak', { ...tuning(), text }));

  return (
    <>
      <Head title={modelName(model)} note={`${(model.bytes / 1e6).toFixed(0)} MB`}>
        <OpenInStudio voice={model.id} />
      </Head>
      <div className="scroll">
        <form
          className="form"
          onSubmit={(event) => {
            event.preventDefault();
            listen(hear().catch(fail));
          }}
        >
          <Text label="Try a sentence" name="text" lines={2} lang={codeOf(model.id)} value={text} onChange={setText} maxLength={400} />
          <div className="row">
            {phrases.length > 0 && <TestPhrase phrases={phrases} text={text} choose={setText} />}
            <Button type="submit" busy={listening}>
              Hear it
            </Button>
          </div>
          {heard && <Sound url={heard} label="the sample" />}
        </form>

        <form
          className="form"
          onSubmit={(event) => {
            event.preventDefault();
            save(
              act(async () => {
                await api('/api/models/save', tuning());
                say('Saved. Voice Studio and new downloads use these settings.');
              }),
            );
          }}
        >
          <h3>How it speaks</h3>
          <Range label="Intonation, even to lively" {...LOOSENESS} value={variety} onChange={setVariety} />
          <Range label="Rhythm, regular to loose" {...LOOSENESS} value={rhythm} onChange={setRhythm} />
          <Text label="Pronunciations" hint="One word per line: word = how to say it" name="words" lines={3} value={words} onChange={setWords} optional />
          <div className="row">
            <Button primary type="submit" busy={saving}>
              Save settings
            </Button>
          </div>
        </form>

        <section className="form">
          <h3>Take it to another computer</h3>
          <div className="row">
            <a className="button" href={`/api/models/package?id=${model.id}&kind=complete`} download>
              Complete package
            </a>
            <a className="button" href={`/api/models/package?id=${model.id}&kind=voice`} download>
              Voice file
            </a>
          </div>
          <small>
            The complete package runs on other computers. The voice file is for another Voice Studio. Both use the saved settings. Licence:{' '}
            {model.license || 'not stated, check the voice’s MODEL_CARD'}. {model.credit && `Credit: ${model.credit}. `}
            The package also holds espeak-ng data, which is GPL-3.0.
          </small>
        </section>
      </div>
    </>
  );
}
