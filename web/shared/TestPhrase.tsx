import { Choice, type Option } from './controls';

export function TestPhrase({ phrases, text, choose }: { phrases: Option[]; text: string; choose: (phrase: string) => void }) {
  const chosen = phrases.find((phrase) => phrase.id === text)?.id ?? '';
  return <Choice bare label="Test phrase" value={chosen} onChange={choose} placeholder="Test phrases" options={phrases} />;
}
