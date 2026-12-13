import { PauseIcon, PlayIcon } from '@phosphor-icons/react';
import { useEffect, useEffectEvent, useRef, useState, useSyncExternalStore } from 'react';
import WaveSurfer from 'wavesurfer.js';
import type { Rating } from './api';
import { Button } from './controls';
import { duration, timecode } from './format';
import { player, type Track } from './player';
import { colour, useScheme } from './theme';
import { TRACE, type Recorder } from './useRecorder';

const HEIGHT = 48;

interface Clip {
  url: string;
  label: string;
  height?: number;
  rate?: (value: Rating) => void;
}

const colours = () => ({ waveColor: colour('--wave'), progressColor: colour('--accent'), cursorColor: colour('--ink') });

export function Sound(props: Clip) {
  return <Player key={props.url} {...props} />;
}

function Player({ url, label, height = HEIGHT, rate }: Clip) {
  const holder = useRef<HTMLDivElement>(null);
  const surfer = useRef<WaveSurfer | null>(null);
  const scheme = useScheme();
  const track = useRef<Track | null>(null);
  const onRate = useEffectEvent((value: Rating) => rate?.(value));
  const active = useSyncExternalStore(player.subscribe, () => track.current !== null && player.snapshot().track === track.current);
  const [playing, setPlaying] = useState(false);
  const [seconds, setSeconds] = useState(0);
  const [broken, setBroken] = useState(false);

  useEffect(() => {
    const made = WaveSurfer.create({
      container: holder.current!,
      url,
      height,
      ...colours(),
      barWidth: 2,
      barGap: 1,
      normalize: true,
    });
    surfer.current = made;
    const mine: Track = {
      element: () => holder.current,
      toggle: () => void made.playPause(),
      pause: () => made.pause(),
      skip: (by) => made.skip(by),
      setRate: (speed) => made.setPlaybackRate(speed, true),
      rate: (value) => onRate(value),
    };
    const remove = player.add(mine);
    made.on('ready', setSeconds);
    made.on('play', () => {
      setPlaying(true);
      player.select(mine);
    });
    made.on('pause', () => setPlaying(false));
    made.on('finish', () => setPlaying(false));
    made.on('interaction', () => player.select(mine));
    made.on('error', () => setBroken(true));
    track.current = mine;
    return () => {
      remove();
      made.destroy();
    };
  }, [url, height]);

  useEffect(() => surfer.current?.setOptions(colours()), [scheme]);

  return (
    <div className="wave" data-active={active || undefined}>
      <Button quiet aria-label={`${playing ? 'Pause' : 'Play'} ${label}`} onClick={() => track.current?.toggle()}>
        {playing ? <PauseIcon weight="fill" aria-hidden /> : <PlayIcon weight="fill" aria-hidden />}
      </Button>
      <div ref={holder} className="wave-line" data-loading={(!seconds && !broken) || undefined} />
      {broken ? <span className="problem">Could not load this audio.</span> : <span className="time">{duration(seconds)}</span>}
    </div>
  );
}

export function Level({ recorder }: { recorder: Recorder }) {
  const { trace } = recorder;
  const from = TRACE - trace.length;
  return (
    <div className="stack">
      <div className="live">
        <svg className="trace" height={HEIGHT} viewBox={`0 0 ${TRACE} ${HEIGHT}`} preserveAspectRatio="none" aria-hidden>
          {trace.map((value, index) => {
            const tall = Math.max(2, value * value * HEIGHT);
            return <rect key={index} x={from + index} y={(HEIGHT - tall) / 2} width={0.65} height={tall} />;
          })}
        </svg>
        <span className="timecode" role="timer">
          {timecode(recorder.seconds)}
        </span>
      </div>
      <div className="meter">
        <span>Input</span>
        <meter aria-label="Microphone level" min={0} max={1} low={0.6} high={0.9} optimum={0.75} value={recorder.level} />
        {recorder.clipped && <strong className="problem">Too loud</strong>}
      </div>
    </div>
  );
}
