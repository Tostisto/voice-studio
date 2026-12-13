import { FilePlusIcon } from '@phosphor-icons/react';
import { Button } from '@shared/controls';
import { RailList, Sidebar } from '@shared/Frame';
import type { Summary } from '../api';

export interface Line {
  key: string;
  text: string;
  ready: boolean;
  voice: string;
}

export const lineId = (key: string) => `sentence-${key}`;

const show = (key: string) => {
  const row = document.getElementById(lineId(key));
  row?.scrollIntoView({ block: 'center', behavior: 'smooth' });
  row?.querySelector('textarea')?.focus({ preventScroll: true });
};

const counted = (sentences: number) => `${sentences} sentence${sentences === 1 ? '' : 's'}`;

interface Props {
  scripts: Summary[];
  selected: string;
  lines: Line[];
  open: (id: string) => void;
  create: () => void;
}

export function History({ scripts, selected, lines, open, create }: Props) {
  const items = scripts
    .toSorted((a, b) => b.updated.localeCompare(a.updated))
    .map((script) => ({ id: script.id, title: script.name, note: counted(script.id === selected && lines.length ? lines.length : script.segments) }));
  return (
    <Sidebar label="Your scripts">
      <div className="sidebar-new">
        <Button disabled={!selected} onClick={create}>
          <FilePlusIcon aria-hidden /> New script
        </Button>
      </div>
      <RailList
        label="Your scripts"
        items={items}
        selected={selected}
        choose={(id) => id !== selected && open(id)}
        detail={
          <ol className="outline" aria-label="Sentences of this script">
            {lines.map((line, index) => (
              <li key={line.key}>
                <button type="button" onClick={() => show(line.key)}>
                  <small>{index + 1}</small>
                  <span>{line.text || 'Empty sentence'}</span>
                  {!line.ready && <small>no audio</small>}
                </button>
              </li>
            ))}
          </ol>
        }
      >
        {!scripts.length && <p className="hint sidebar-hint">Scripts you edit sentence by sentence are kept here.</p>}
      </RailList>
    </Sidebar>
  );
}
