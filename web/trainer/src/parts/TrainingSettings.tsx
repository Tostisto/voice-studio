import { useState, type ReactNode } from 'react';
import { Amount, Button, Choice } from '@shared/controls';
import { languageName } from '@shared/languages';
import { changed, NORMAL, withCurrent, type Chosen } from '../logic';

const LENGTHS = [
  { id: 200, label: 'Short, 200 epochs' },
  { id: 1000, label: 'Normal, 1000 epochs' },
  { id: 2000, label: 'Long, 2000 epochs' },
];
const PACES = [
  { id: 0.0001, label: 'Careful' },
  { id: 0.0002, label: 'Normal' },
  { id: 0.0004, label: 'Fast' },
];
const SIZES = [
  { id: 'fp16', label: 'Small' },
  { id: 'full', label: 'Full precision, twice the size' },
];
const BATCHES = [
  { id: 8, label: '8, if memory runs out' },
  { id: 16, label: '16, normal' },
  { id: 24, label: '24' },
  { id: 32, label: '32, needs a large GPU' },
];
const SAVES = [
  { id: 0, label: 'Automatic, fastest' },
  { id: 1, label: 'After every epoch' },
  { id: 5, label: 'Every 5 epochs' },
  { id: 10, label: 'Every 10 epochs' },
];

interface Props {
  language: string;
  chosen: Chosen;
  change: (values: Partial<Chosen>) => void;
  bases: string[];
  startedFrom: string | null;
  children: ReactNode;
}

export function TrainingSettings({ language, chosen, change, bases, startedFrom, children }: Props) {
  const stock = `The stock ${languageName(language)} voice`;
  const [preset, setPreset] = useState(0);
  const pick = (values: Partial<Chosen>) => {
    change(values);
    setPreset((n) => n + 1);
  };
  return (
    <div className="setting-list">
      <Setting
        label="Starts from"
        hint={startedFrom === null ? 'Another voice of yours in the same language helps if it sounds similar.' : 'Fixed once the voice has begun training.'}
      >
        {startedFrom === null ? (
          <Choice
            bare
            label="Starts from"
            value={chosen.base}
            options={[{ id: '', label: stock }, ...bases.map((id) => ({ id, label: `Your voice ${id}` }))]}
            onChange={(base) => change({ base })}
          />
        ) : (
          <span>{startedFrom || stock}</span>
        )}
      </Setting>
      <Setting label="Length" hint="Short is enough for a first listen. One epoch reads every recording once.">
        <Choice
          bare
          label="Length"
          value={chosen.epochs}
          options={withCurrent(LENGTHS, chosen.epochs, `Your own, ${chosen.epochs} epochs`)}
          onChange={(epochs) => pick({ epochs })}
        />
      </Setting>
      <Setting label="Learning" hint="Careful stays closer to the voice it starts from. Fast changes more, and can spoil it.">
        <Choice
          bare
          label="Learning"
          value={chosen.learningRate}
          options={withCurrent(PACES, chosen.learningRate, `Your own, ${chosen.learningRate}`)}
          onChange={(learningRate) => pick({ learningRate })}
        />
      </Setting>
      <Setting label="Model size" hint="For the voice you install or download.">
        <Choice bare label="Model size" value={chosen.precision} options={SIZES} onChange={(precision) => change({ precision })} />
      </Setting>
      {children}
      <details>
        <summary>Advanced</summary>
        <div className="form" key={preset}>
          <Amount label="Epochs" value={chosen.epochs} onChange={(epochs) => change({ epochs })} min={10} max={4000} hint="10 to 4000" />
          <Amount
            label="Learning rate"
            value={chosen.learningRate}
            onChange={(learningRate) => change({ learningRate })}
            min={0.000001}
            max={0.001}
            hint="0.0002 is normal, 0.001 is the most"
          />
          <Amount
            label="Learning rate left at the end"
            value={chosen.finalRatio}
            onChange={(finalRatio) => change({ finalRatio })}
            min={0.01}
            max={1}
            hint="A share of the rate above. 0.05 is normal, 1 never slows down"
          />
          <Amount
            label="Weight of the recordings’ sound"
            value={chosen.melWeight}
            onChange={(melWeight) => change({ melWeight: Math.round(melWeight) })}
            min={10}
            max={100}
            hint="45 is normal. Higher copies the recordings more closely"
          />
          <Choice label="Sentences at once" value={chosen.batchSize} onChange={(batchSize) => change({ batchSize })} options={BATCHES} />
          <Choice label="Save progress" value={chosen.saveEvery} onChange={(saveEvery) => change({ saveEvery })} options={SAVES} />
        </div>
      </details>
      {changed(chosen) && (
        <div className="row">
          <Button quiet onClick={() => pick({ ...NORMAL, base: chosen.base })}>
            Back to normal settings
          </Button>
        </div>
      )}
    </div>
  );
}

export function Setting({ label, hint, children }: { label: string; hint: string; children: ReactNode }) {
  return (
    <div className="setting">
      <div>
        {label}
        <small>{hint}</small>
      </div>
      {children}
    </div>
  );
}
