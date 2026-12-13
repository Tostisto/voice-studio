export function parseRespellings(text: string): Record<string, string> {
  const entries = text.split('\n').flatMap((line) => {
    const [word = '', ...said] = line.split('=');
    const respelling = said.join('=').trim();
    return word.trim() && respelling ? [[word.trim(), respelling] as const] : [];
  });
  return Object.fromEntries(entries);
}

export function badRespellings(text: string): string[] {
  return text.split('\n').filter((line) => line.trim() && Object.keys(parseRespellings(line)).length === 0);
}

export function strictRespellings(text: string): Record<string, string> {
  const [bad] = badRespellings(text);
  if (bad) throw new Error(`Write this line as "word = how to say it": ${bad}`);
  return parseRespellings(text);
}

export const respellingLines = (entries: Record<string, string>) =>
  Object.entries(entries)
    .map(([word, said]) => `${word} = ${said}`)
    .join('\n');
