import { useState } from 'react';
import { composing } from '@shared/Composer';

export function Words(props: { label: string; lang: string; value: string; save: (text: string) => Promise<unknown>; onEdit?: (text: string) => void }) {
  const [draft, setDraft] = useState<string | null>(null);
  const change = (text: string | null) => {
    setDraft(text);
    props.onEdit?.(text ?? props.value);
  };
  const save = async () => {
    if (draft === null) return;
    if (!draft.trim() || draft.trim() === props.value) change(null);
    else
      await props.save(draft.trim()).then(
        () => setDraft((now) => (now === draft ? null : now)),
        () => undefined,
      );
  };
  return (
    <textarea
      className="words"
      lang={props.lang}
      rows={2}
      aria-label={props.label}
      value={draft ?? props.value}
      onChange={(event) => change(event.target.value)}
      onBlur={() => void save()}
      onKeyDown={(event) => {
        if (event.key === 'Escape') change(null);
        if (event.key !== 'Enter' || event.shiftKey) return;
        event.preventDefault();
        if (!composing(event)) event.currentTarget.blur();
      }}
    />
  );
}
