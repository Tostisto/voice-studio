export function voiceName(name: string): string {
  const short = /^[a-z]{2,3}_[A-Z]{2}-(.+)-\w+$/.exec(name)?.[1];
  return short ? short[0]!.toUpperCase() + short.slice(1) : name.replace(/ \(cloned voice\)$/, '');
}
