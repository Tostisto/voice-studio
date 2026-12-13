import { useCallback, useId, useRef, useState, type ComponentProps, type CSSProperties, type MouseEvent, type ReactNode } from 'react';

export function useBusy() {
  const [count, setCount] = useState(0);
  const track = useCallback((work: unknown) => {
    if (!(work instanceof Promise)) return;
    setCount((n) => n + 1);
    const finish = () => setCount((n) => n - 1);
    work.then(finish, finish);
  }, []);
  return [count > 0, track] as const;
}

export function Button({
  primary,
  quiet,
  busy,
  onClick,
  disabled,
  ...props
}: Omit<ComponentProps<'button'>, 'onClick'> & { primary?: boolean; quiet?: boolean; busy?: boolean; onClick?: () => unknown }) {
  const [working, track] = useBusy();
  const waits = busy || working;
  return (
    <button
      type="button"
      className={`button ${primary ? 'primary' : quiet ? 'quiet' : ''}`}
      disabled={disabled}
      aria-busy={waits || undefined}
      onClick={(event: MouseEvent) => (waits ? event.preventDefault() : track(onClick?.()))}
      {...props}
    />
  );
}

export interface Option<Id extends string | number = string> {
  id: Id;
  label: string;
  disabled?: boolean;
}

export function Choice<Id extends string | number>(props: {
  label: string;
  value: NoInfer<Id> | '';
  options: Option<Id>[];
  onChange: (id: Id) => void;
  placeholder?: string;
  bare?: boolean;
}) {
  const pick = (value: string) => {
    const option = props.options.find((o) => String(o.id) === value);
    if (option) props.onChange(option.id);
  };
  const select = (
    <select aria-label={props.bare ? props.label : undefined} value={props.value} onChange={(event) => pick(event.target.value)}>
      {props.placeholder && (
        <option value="" disabled hidden>
          {props.placeholder}
        </option>
      )}
      {props.options.map((o) => (
        <option key={o.id} value={o.id} disabled={o.disabled}>
          {o.label}
        </option>
      ))}
    </select>
  );
  if (props.bare) return select;
  return (
    <label className="field">
      {props.label}
      {select}
    </label>
  );
}

export function Text({
  label,
  hint,
  lines,
  optional,
  onChange,
  ...props
}: {
  label: string;
  name: string;
  hint?: string;
  lines?: number;
  optional?: boolean;
  lang?: string;
  value?: string;
  pattern?: string;
  maxLength?: number;
  placeholder?: string;
  onBlur?: () => void;
  onChange?: (value: string) => void;
}) {
  const shared = { ...props, required: !optional, autoComplete: 'off' };
  return (
    <label className="field">
      {label}
      {lines ? (
        <textarea rows={lines} {...shared} onChange={(event) => onChange?.(event.target.value)} />
      ) : (
        <input {...shared} onChange={(event) => onChange?.(event.target.value)} />
      )}
      {hint && <small>{hint}</small>}
    </label>
  );
}

export function NameField() {
  return <Text label="Short name" name="name" pattern="[a-z0-9_]{1,40}" hint="Lower-case letters, digits and _" />;
}

export function Amount(props: {
  label: string;
  value: number;
  onChange: (value: number) => void;
  min: number;
  max: number;
  hint?: string;
  onEnd?: () => void;
}) {
  return (
    <label className="field">
      {props.label}
      <input
        type="number"
        step="any"
        min={props.min}
        max={props.max}
        required
        defaultValue={props.value}
        onChange={({ target }) => target.validity.valid && props.onChange(target.valueAsNumber)}
        onBlur={({ target }) => {
          if (!target.validity.valid) target.value = String(props.value);
          props.onEnd?.();
        }}
      />
      {props.hint && <small>{props.hint}</small>}
    </label>
  );
}

export function Range(props: {
  label: string;
  value: number;
  min: number;
  max: number;
  step: number;
  show: (value: number) => string;
  onChange: (value: number) => void;
  onEnd?: () => void;
}) {
  return (
    <label className="range" style={{ '--at': `${((props.value - props.min) / (props.max - props.min)) * 100}%` } as CSSProperties}>
      <span>{props.label}</span>
      <output>{props.show(props.value)}</output>
      <input
        type="range"
        min={props.min}
        max={props.max}
        step={props.step}
        value={props.value}
        onChange={(event) => props.onChange(event.target.valueAsNumber)}
        onPointerUp={props.onEnd}
        onKeyUp={props.onEnd}
      />
    </label>
  );
}

export function Consent({ children }: { children: ReactNode }) {
  return (
    <label className="check">
      <input type="checkbox" name="consent" value="yes" required />
      {children}
    </label>
  );
}

export function Popup({ label, title, menu, children }: { label: ReactNode; title?: string; menu?: boolean; children: ReactNode }) {
  const id = useId();
  const panel = useRef<HTMLDivElement>(null);
  return (
    <>
      <button type="button" className="button quiet" popoverTarget={id} aria-label={title}>
        {label}
      </button>
      <div
        ref={panel}
        id={id}
        popover="auto"
        role="presentation"
        className={menu ? 'menu' : undefined}
        onClick={(event) => menu && (event.target as Element).closest('button, a') && panel.current?.hidePopover()}
      >
        {children}
      </div>
    </>
  );
}

const AUDIO = '.wav,.mp3,.m4a,.flac';

export function FileButton(props: {
  children: ReactNode;
  accept?: string;
  title?: string;
  disabled?: boolean;
  single?: boolean;
  choose: (files: File[]) => void;
}) {
  const input = useRef<HTMLInputElement>(null);
  return (
    <>
      <button type="button" className="button" title={props.title} disabled={props.disabled} onClick={() => input.current!.click()}>
        {props.children}
      </button>
      <input
        ref={input}
        type="file"
        accept={props.accept ?? AUDIO}
        multiple={!props.single}
        hidden
        onChange={({ target }) => {
          const files = [...(target.files ?? [])];
          target.value = '';
          if (files.length) props.choose(files);
        }}
      />
    </>
  );
}
