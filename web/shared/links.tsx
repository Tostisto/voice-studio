import { ArrowRightIcon } from '@phosphor-icons/react';

const PORTS = { studio: 5026, lab: 5027, trainer: 5028 };

export const appUrl = (id: keyof typeof PORTS, place: Record<string, string> = {}) => `http://${location.hostname}:${PORTS[id]}/?${new URLSearchParams(place)}`;

export function OpenInStudio({ voice }: { voice: string }) {
  return (
    <a className="button" href={appUrl('studio', { voice })}>
      Open in Studio <ArrowRightIcon aria-hidden />
    </a>
  );
}
