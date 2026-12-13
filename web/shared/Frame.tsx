import { CaretDownIcon, XIcon } from '@phosphor-icons/react';
import { useState, type ReactNode } from 'react';
import { Button } from './controls';
import { ThemeToggle } from './theme';

export interface Notice {
  text: string;
  bad: boolean;
  dismiss?: () => void;
}

export function Frame(props: { name: string; bar?: ReactNode; notice: Notice | null; children: ReactNode }) {
  const { notice } = props;
  return (
    <div className="app">
      <header className="bar">
        <h1>{props.name}</h1>
        {props.bar}
        <p className="notice" role="status" data-bad={notice?.bad || undefined}>
          <span key={notice?.text}>{notice?.text}</span>
        </p>
        {notice?.bad && notice.dismiss && (
          <Button quiet aria-label="Dismiss the message" onClick={notice.dismiss}>
            <XIcon aria-hidden />
          </Button>
        )}
        <ThemeToggle />
      </header>
      {props.children}
    </div>
  );
}

export function Sidebar({ label, children }: { label: string; children: ReactNode }) {
  const [open, setOpen] = useState(false);
  return (
    <aside className="sidebar" data-unfolded={open || undefined}>
      <button type="button" className="sidebar-toggle" aria-expanded={open} onClick={() => setOpen(!open)}>
        {label} <CaretDownIcon aria-hidden />
      </button>
      <div className="sidebar-body" role="presentation" onClick={(event) => (event.target as Element).closest('button') && setOpen(false)}>
        {children}
      </div>
    </aside>
  );
}

export interface Entry {
  id: string;
  title: string;
  note: string;
  lang?: string;
  live?: boolean;
}

export function RailList(props: { label: string; items: Entry[]; selected: string; choose: (id: string) => void; detail?: ReactNode; children?: ReactNode }) {
  return (
    <nav aria-label={props.label}>
      <h2>{props.label}</h2>
      <ul>
        {props.items.map((item) => (
          <li key={item.id}>
            <button type="button" className="sidebar-item" aria-current={item.id === props.selected || undefined} onClick={() => props.choose(item.id)}>
              <span lang={item.lang}>{item.title}</span>
              {item.note && <small data-live={item.live || undefined}>{item.note}</small>}
            </button>
            {item.id === props.selected && props.detail}
          </li>
        ))}
      </ul>
      {props.children}
    </nav>
  );
}

export function Head({ title, note, children }: { title: string; note?: ReactNode; children?: ReactNode }) {
  return (
    <header className="head">
      <h2>{title}</h2>
      {note && <small>{note}</small>}
      <div className="row end">{children}</div>
    </header>
  );
}

export function Loading() {
  return (
    <div className="column loading" role="status" aria-busy>
      <span className="visually-hidden">Loading</span>
      {['heading', 'box', 'line', 'line', 'line'].map((kind, index) => (
        <span key={index} className={`skeleton ${kind}`} aria-hidden />
      ))}
    </div>
  );
}
