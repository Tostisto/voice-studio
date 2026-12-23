import type { Script } from '../api';

export function Progress({ history }: { history: Script['history'] }) {
  if (history.length < 2) return null;
  const values = history.map((point) => point.distance);
  const low = Math.min(...values);
  const high = Math.max(...values);
  const x = (index: number) => (index / (history.length - 1)) * 100;
  const y = (value: number) => 95 - ((value - low) / (high - low || 1)) * 90;
  const last = history.at(-1)!;
  return (
    <figure>
      <svg
        viewBox="0 0 100 100"
        preserveAspectRatio="none"
        width="100%"
        height="110"
        role="img"
        aria-label={`Distance from the recordings, from ${values[0]} to ${last.distance}`}
      >
        {history.map(
          (point, index) =>
            index > 0 &&
            point.stage !== history[index - 1]!.stage && (
              <line key={index} x1={x(index)} x2={x(index)} y1={0} y2={100} stroke="var(--edge)" vectorEffect="non-scaling-stroke" />
            ),
        )}
        <polyline
          fill="none"
          stroke="currentColor"
          vectorEffect="non-scaling-stroke"
          points={values.map((value, index) => `${x(index)},${y(value)}`).join(' ')}
        />
      </svg>
      <figcaption>
        Distance from your recordings: now {last.distance.toFixed(3)}, best {low.toFixed(3)}. It settles before the voice stops improving, so trust your ears.
      </figcaption>
    </figure>
  );
}
