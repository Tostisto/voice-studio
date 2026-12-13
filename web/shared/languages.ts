const names = new Intl.DisplayNames(['en'], { type: 'language' });

export const codeOf = (language: string): string => language.split(/[-_]/)[0]!;

export const languageName = (language: string): string => names.of(codeOf(language)) ?? language;

const rank = (code: string) => ['cs', 'en'].indexOf(code) + 1 || 3;

export function languagesOf(tags: string[]): { id: string; label: string }[] {
  return [...new Set(tags.map(codeOf))]
    .map((id) => ({ id, label: languageName(id) }))
    .toSorted((a, b) => rank(a.id) - rank(b.id) || a.label.localeCompare(b.label));
}
