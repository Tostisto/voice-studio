import { defineConfig } from 'vitest/config';
import { alias } from './page.ts';

export default defineConfig({ resolve: { alias } });
