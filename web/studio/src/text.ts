export function textOf(name: string, content: string): string {
  if (!name.toLowerCase().endsWith('.srt')) return content.trim();
  return content
    .replace(/\r/g, '')
    .split(/\n{2,}/)
    .map((block) => {
      const lines = block.split('\n');
      const timing = lines.findIndex((line) => line.includes('-->'));
      return lines
        .slice(timing + 1)
        .join(' ')
        .replace(/<[^>]*>/g, '')
        .trim();
    })
    .filter(Boolean)
    .join('\n');
}

export const looksCzech = (text: string): boolean => /[ěřů]/i.test(text);

const LONGEST_NAME = 40;

export function nameFor(text: string): string {
  const line = text.trim().split('\n')[0]!;
  if (line.length <= LONGEST_NAME) return line;
  return line
    .slice(0, LONGEST_NAME + 1)
    .replace(/\s+\S*$/, '')
    .slice(0, LONGEST_NAME)
    .replace(/\s\S$/, '');
}

export function voiceGroups<T extends { engine: string; trained: boolean }>(voices: T[]): { title: string; voices: T[] }[] {
  const cloned = (voice: T) => voice.engine === 'clone';
  return [
    { title: 'Trained by you', voices: voices.filter((v) => v.trained) },
    { title: 'Cloned', voices: voices.filter(cloned) },
    { title: 'Ready-made', voices: voices.filter((v) => !v.trained && !cloned(v)) },
  ].filter((group) => group.voices.length > 0);
}

export const FAVOURITES = ['supertonic-3', 'supertonic-10'];

export function byPreference<T extends { id: string }>(voices: T[]): T[] {
  const rank = (voice: T) => FAVOURITES.indexOf(voice.id) + 1 || FAVOURITES.length + 1;
  return voices.toSorted((a, b) => rank(a) - rank(b));
}
