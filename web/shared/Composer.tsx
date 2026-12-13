import { useRef, type KeyboardEvent, type ReactNode } from 'react';
import { Button } from './controls';

const IME_KEY_CODE = 229;

export const composing = (event: KeyboardEvent) => event.nativeEvent.isComposing || event.keyCode === IME_KEY_CODE;

export function Composer(props: {
  label: string;
  lang?: string;
  placeholder: string;
  value: string;
  onChange: (text: string) => void;
  submit: () => void;
  action: string;
  busy: boolean;
  disabled?: boolean;
  maxLength?: number;
  children: ReactNode;
}) {
  const form = useRef<HTMLFormElement>(null);
  const ready = !props.disabled && !props.busy && Boolean(props.value.trim());
  return (
    <form
      ref={form}
      className="composer"
      onSubmit={(event) => {
        event.preventDefault();
        if (ready) props.submit();
      }}
    >
      <textarea
        lang={props.lang ?? 'cs'}
        rows={2}
        aria-label={props.label}
        placeholder={props.placeholder}
        maxLength={props.maxLength}
        value={props.value}
        onChange={(event) => props.onChange(event.target.value)}
        onKeyDown={(event) => {
          if (event.key !== 'Enter' || event.shiftKey) return;
          event.preventDefault();
          if (!composing(event)) form.current?.requestSubmit();
        }}
      />
      <div className="compose-bar">
        {props.children}
        <Button primary type="submit" busy={props.busy} disabled={!ready}>
          {props.action}
        </Button>
      </div>
    </form>
  );
}
