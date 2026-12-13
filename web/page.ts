import { fileURLToPath } from 'node:url';
import react from '@vitejs/plugin-react';
import type { UserConfig } from 'vite';

export const alias = { '@shared': fileURLToPath(new URL('shared', import.meta.url)) };

export const page = (port: number, api: number): UserConfig => ({
  plugins: [react()],
  resolve: { alias },
  build: { license: { fileName: 'THIRD-PARTY-NOTICES.txt' }, chunkSizeWarningLimit: 800 },
  server: { port, proxy: { '/api': `http://127.0.0.1:${api}`, '/audio': `http://127.0.0.1:${api}` } },
});
