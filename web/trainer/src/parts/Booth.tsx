import { memo } from 'react';
import type { Fail } from '@shared/actions';
import { Button } from '@shared/controls';
import { Level } from '@shared/Sound';
import { useRecorder } from '@shared/useRecorder';
import type { Script } from '../api';
import { linesOf, microphoneAdvice, rareSounds } from '../logic';

export function MicrophoneTest({ fail }: { fail: Fail }) {
  const recorder = useRecorder(async () => undefined, fail);
  const advice = !recorder.recording && recorder.levels.length > 0 ? microphoneAdvice(recorder.levels) : null;
  return (
    <details>
      <summary>Microphone test</summary>
      <p>Stay quiet for two seconds, then say a sentence at your normal volume.</p>
      <Button onClick={recorder.toggle}>{recorder.recording ? 'Stop the test' : 'Test the microphone'}</Button>
      {recorder.recording && <Level recorder={recorder} />}
      {advice?.length === 0 && <p>Good. Keep this distance and volume.</p>}
      {advice?.map((line) => (
        <p key={line} className="problem">
          {line}
        </p>
      ))}
    </details>
  );
}

export const Coverage = memo(function Coverage({ script }: { script: Script }) {
  const rare = rareSounds(
    linesOf(script).map((line) => line.text),
    script.language,
  );
  if (rare.length === 0) return null;
  return <small>Rare in this script: {rare.join(', ')}. Add sentences with them if the voice should say them well.</small>;
});
