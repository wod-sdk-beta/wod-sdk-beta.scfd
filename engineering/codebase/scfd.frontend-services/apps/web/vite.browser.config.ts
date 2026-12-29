import { defineConfig, mergeConfig } from 'vite';
import app from './vite.config';

/** The browser suite's build: the console as it ships, and `/harness.js`, which draws one part over a page. */
export default defineConfig((env) =>
  mergeConfig(app(env), {
    build: {
      rollupOptions: {
        input: { index: 'index.html', harness: 'browser/Harness.ts' },
        // The harness is called by its export, which a page's own entry loses.
        preserveEntrySignatures: 'exports-only',
        output: { entryFileNames: '[name].js' },
      },
    },
  }),
);
