import { memo } from 'react';

export const TrackRow = memo(function TrackRow(props: { id: string; number: string; text: string; lang: string; note: string; open: (id: string) => void }) {
  return (
    <button type="button" aria-expanded={false} onClick={() => props.open(props.id)}>
      {props.number && <small>{props.number}</small>}
      <span lang={props.lang}>{props.text || '(no words heard)'}</span>
      <small>{props.note}</small>
    </button>
  );
});
