import { fileURLToPath } from 'node:url';
import tailwindcss from '@tailwindcss/vite';
import vue from '@vitejs/plugin-vue';
import { colorModeScript } from '@wod-sdk-beta/fe/foundation/primitives';
import { getTheme, themeToCss } from '@wod-sdk-beta/fe/foundation/themes';
import { defineConfig, loadEnv, type Plugin } from 'vite';
import mkcert from 'vite-plugin-mkcert';
import { ThemeStorageKey } from './src/bootstrap/theme';

/** Holds the build's version: CI passes `APP_VERSION`; a local build is `dev`. */
const version = process.env.APP_VERSION || 'dev';

/** The console's one theme; `index.html` carries its class, `theme-platform`. */
const ConsoleTheme = 'platform';

/** The virtual stylesheet `main.ts` imports after `index.css`. */
const ThemeStylesId = 'virtual:scfd-theme.css';

/** Provides `virtual:scfd-theme.css`: the console's one theme, light and dark, in place of the sdk's `themes.css`. */
function themeStyles(): Plugin {
  const theme = getTheme(ConsoleTheme);
  if (!theme) throw new Error(`The fe sdk has no '${ConsoleTheme}' theme.`);
  const source = themeToCss(theme);
  const resolved = `\0${ThemeStylesId}`;
  return {
    name: 'scfd-theme-styles',
    resolveId: (id) => (id === ThemeStylesId ? resolved : undefined),
    load: (id) => (id === resolved ? source : undefined),
  };
}

/** Serves and emits `/theme.js`: the fe sdk's pre-paint colour script, so a dark console never flashes light. */
function themeScript(): Plugin {
  const source = colorModeScript({ storageKey: ThemeStorageKey });
  return {
    name: 'scfd-theme-script',
    configureServer(server) {
      server.middlewares.use('/theme.js', (_request, response) => {
        response.setHeader('Content-Type', 'text/javascript');
        response.end(source);
      });
    },
    generateBundle() {
      this.emitFile({ type: 'asset', fileName: 'theme.js', source });
    },
  };
}

export default defineConfig(({ command, mode }) => {
  // This app's env files and the shell, which wins.
  const env = loadEnv(mode, fileURLToPath(new URL('.', import.meta.url)), 'VITE_');
  const https = !['http', 'demo'].includes(mode) && env.VITE_HTTPS !== 'false';

  const api = { target: env.VITE_API_TARGET ?? 'https://localhost:8400', changeOrigin: false, secure: false };

  return {
    base: '/',
    define: { __APP_VERSION__: JSON.stringify(version) },
    plugins: [
      vue(),
      tailwindcss(),
      themeStyles(),
      themeScript(),
      ...(command === 'serve' && https ? [mkcert()] : []),
      {
        name: 'scfd-console-manifest',
        generateBundle() {
          this.emitFile({
            type: 'asset',
            fileName: 'scfd-console.json',
            source: JSON.stringify({
              contract: 'scfd.console.v1',
              version,
              sourceRevision: process.env.VCS_REF ?? null,
            }),
          });
        },
      },
    ],
    build: { outDir: 'dist', emptyOutDir: true, target: 'es2022' },
    server: {
      host: 'localhost',
      port: 8398,
      strictPort: true,
      https: https ? {} : undefined,
      proxy: {
        '/api': api,
        // The hubs are the API's too, over web sockets.
        '/hubs': { ...api, ws: true },
      },
    },
  };
});
