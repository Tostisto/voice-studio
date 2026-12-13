import { ArrowCounterClockwiseIcon, SlidersHorizontalIcon } from '@phosphor-icons/react';
import { useState } from 'react';
import { Amount, Button, Popup, Range, Text } from '@shared/controls';
import { codeOf, languageName } from '@shared/languages';
import { appUrl } from '@shared/links';
import { badRespellings, parseRespellings, respellingLines } from '@shared/respellings';
import type { Settings, Voice } from '../api';
import { looksCzech } from '../text';
import { VoicePicker } from './VoicePicker';

const WIDEST_SLIDER = 1000;

interface Props {
  voices: Voice[];
  refresh: () => void;
  settings: Settings;
  change: (next: Partial<Settings>) => void;
  commit: () => void;
  pauses: boolean;
  mixed: boolean;
  text: string;
}

export function SettingsPanel({ voices, refresh, settings, change, commit, pauses, mixed, text }: Props) {
  const voice = voices.find((v) => v.id === settings.voice);
  const [words, setWords] = useState(() => respellingLines(settings.pronunciations));
  const [bad] = badRespellings(words);
  const [resets, setResets] = useState(0);
  const set = (next: Partial<Settings>) => {
    change(next);
    commit();
  };
  return (
    <div className="settings">
      <div className="row">
        <VoicePicker voices={voices} refresh={refresh} settings={settings} choose={(id) => set({ voice: id, parameters: {} })} />
        {voice?.adjustableSpeed === false && !mixed ? (
          <small>A cloned voice keeps the speed of its sample.</small>
        ) : (
          <Range
            label="Speed"
            show={(v) => `${v}×`}
            min={0.75}
            max={1.5}
            step={0.05}
            value={settings.speed}
            onChange={(speed) => change({ speed })}
            onEnd={commit}
          />
        )}
        <Popup
          label={
            <>
              <SlidersHorizontalIcon aria-hidden /> More settings
            </>
          }
        >
          <div className="stack sheet">
            {pauses && (
              <Range
                label="Pause between sentences"
                show={(v) => `${v} s`}
                min={0}
                max={3}
                step={0.05}
                value={settings.pause}
                onChange={(pause) => change({ pause })}
                onEnd={commit}
              />
            )}
            {voice?.parameters?.map((parameter) => {
              const shared = {
                label: parameter.label,
                min: parameter.minimum,
                max: parameter.maximum,
                value: settings.parameters[parameter.id] ?? parameter.default,
                onChange: (next: number) => change({ parameters: { ...settings.parameters, [parameter.id]: next } }),
                onEnd: commit,
              };
              const key = `${voice.id} ${parameter.id} ${resets}`;
              return parameter.maximum > WIDEST_SLIDER ? <Amount key={key} {...shared} /> : <Range key={key} show={String} step={parameter.step} {...shared} />;
            })}
            {Boolean(voice?.parameters?.length) && (
              <Button
                quiet
                onClick={() => {
                  set({ parameters: {} });
                  setResets(resets + 1);
                }}
              >
                <ArrowCounterClockwiseIcon aria-hidden /> Reset voice settings
              </Button>
            )}
            <Text
              label="Pronunciations"
              hint="One per line: word = how to say it"
              name="pronunciations"
              lines={4}
              placeholder="meeting = mítink"
              optional
              value={words}
              onChange={(typed) => {
                setWords(typed);
                change({ pronunciations: parseRespellings(typed) });
              }}
              onBlur={commit}
            />
            {bad && <p className="problem">Not used, it needs a “=”: {bad}</p>}
            {voice?.trained && <a href={appUrl('trainer', { view: 'models', model: voice.id })}>Change how this voice speaks everywhere, in Trainer</a>}
            {voice && (
              <small>
                Licence: {voice.license}
                {voice.credit && `. Credit: ${voice.credit}`}
              </small>
            )}
          </div>
        </Popup>
      </div>
      {voice && codeOf(voice.language) !== 'cs' && looksCzech(text) && (
        <p className="problem">This text looks Czech, but the voice speaks {languageName(voice.language)}. Choose a Czech voice for it.</p>
      )}
    </div>
  );
}
