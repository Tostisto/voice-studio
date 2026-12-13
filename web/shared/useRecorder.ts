import { useCallback, useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { Fail } from './actions';
import { level, LEVEL_RANGE_DB } from './format';

export const TRACE = 120;

const CLIP = 1 - 0.1 / LEVEL_RANGE_DB;
const METER_MS = 50;

const release = (stream?: MediaStream) => stream?.getTracks().forEach((track) => track.stop());

export interface Recorder {
  recording: boolean;
  saving: boolean;
  level: number;
  trace: number[];
  levels: number[];
  toggle: () => void;
  seconds: number;
  clipped: boolean;
}

export function useRecorder(done: (audio: Blob) => Promise<void>, fail: Fail): Recorder {
  const [recording, setRecording] = useState(false);
  const [meter, setMeter] = useState(0);
  const [trace, setTrace] = useState<number[]>([]);
  const [levels, setLevels] = useState<number[]>([]);
  const [seconds, setSeconds] = useState(0);
  const [clipped, setClipped] = useState(false);
  const active = useRef<MediaRecorder | null>(null);
  const busy = useRef(false);
  const [saving, setSaving] = useState(false);
  const gone = useRef(false);
  const callbacks = useRef({ done, fail });
  useLayoutEffect(() => {
    callbacks.current = { done, fail };
  }, [done, fail]);

  const start = useCallback(async () => {
    busy.current = true;
    let stream: MediaStream | undefined;
    let audio: AudioContext | undefined;
    try {
      stream = await navigator.mediaDevices.getUserMedia({
        audio: { echoCancellation: false, noiseSuppression: false, autoGainControl: false },
      });
      if (gone.current) {
        release(stream);
        return;
      }
      const recorder = new MediaRecorder(stream);
      recorder.start();
      audio = new AudioContext();
      const analyser = audio.createAnalyser();
      audio.createMediaStreamSource(stream).connect(analyser);
      const window = new Float32Array(analyser.fftSize);
      const heard: number[] = [];
      const started = performance.now();
      const timer = setInterval(() => {
        analyser.getFloatTimeDomainData(window);
        const now = level(window);
        heard.push(now);
        setMeter(now);
        setTrace(heard.slice(-TRACE));
        setSeconds((performance.now() - started) / 1000);
        if (now >= CLIP) setClipped(true);
      }, METER_MS);
      const chunks: Blob[] = [];
      recorder.ondataavailable = (event) => chunks.push(event.data);
      recorder.onstop = () => {
        clearInterval(timer);
        void audio?.close();
        release(stream);
        active.current = null;
        setRecording(false);
        setMeter(0);
        setLevels(heard);
        busy.current = true;
        setSaving(true);
        void callbacks.current
          .done(new Blob(chunks))
          .catch(callbacks.current.fail)
          .finally(() => {
            busy.current = false;
            setSaving(false);
          });
      };
      active.current = recorder;
      setTrace([]);
      setLevels([]);
      setSeconds(0);
      setClipped(false);
      setRecording(true);
    } catch (error) {
      release(stream);
      void audio?.close();
      callbacks.current.fail(error);
    } finally {
      busy.current = false;
    }
  }, []);

  const toggle = useCallback(() => {
    if (active.current) active.current.stop();
    else if (!busy.current) void start();
  }, [start]);

  useEffect(() => {
    gone.current = false;
    return () => {
      gone.current = true;
      active.current?.stop();
    };
  }, []);

  return { recording, saving, level: meter, trace, levels, toggle, seconds, clipped };
}
