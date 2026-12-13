import { useCallback, useEffect, useState } from 'react';

export function useObjectUrl() {
  const [url, setUrl] = useState('');
  useEffect(() => () => URL.revokeObjectURL(url), [url]);
  const show = useCallback((blob: Blob) => setUrl(URL.createObjectURL(blob)), []);
  return [url, show] as const;
}
