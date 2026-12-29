// Pictures of the demo in real Safari on an iPhone simulator of its own, for a look before a release; no window opens.
import { execFileSync } from 'node:child_process';
import { setTimeout as wait } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';
import { build, preview } from 'vite';
import { ConsolePages } from '../browser/ConsolePages.ts';

/** The phone to look at: `pnpm iphone-check 'iPhone SE (3rd generation)'` takes a small one. */
const device = process.argv[2] ?? 'iPhone 18 Pro';
const Port = 8467;
const Pages = {
  sources: ConsolePages.sources,
  posts: ConsolePages['source posts'],
  'processed-post': ConsolePages['processed post'],
  gate: `${ConsolePages.pipeline}/canvas`,
  overview: `${ConsolePages.pipeline}/overview`,
};
/** A page is taken for drawn once Safari has asked for nothing more this long (ms). */
const QuietMs = 4000;
/** How long Safari may take over one page, its own start included (ms). */
const PageMs = 180_000;

process.chdir(fileURLToPath(new URL('..', import.meta.url)));
const output = 'node_modules/.playwright/iphone';
/** Runs `simctl`; what it says beside its answer shows only when it fails. */
const simctl = (...args) => execFileSync('xcrun', ['simctl', ...args], { encoding: 'utf8', stdio: 'pipe' }).trim();

const demo = { mode: 'demo', logLevel: 'error', build: { outDir: `${output}/demo` } };
execFileSync('pnpm', ['--filter', '@wod-sdk-beta/fe-scfd', 'build:code'], { stdio: 'inherit' });
await build(demo);
const server = await preview({ ...demo, preview: { port: Port, strictPort: true } });
let askedAt = 0;
server.httpServer.on('request', () => (askedAt = Date.now()));

const phone = simctl('create', 'scfd-iphone-check', device);
process.on('exit', () => {
  try {
    simctl('shutdown', phone);
  } finally {
    simctl('delete', phone);
  }
});
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => process.exit(1));

simctl('bootstatus', phone, '-b');
// Safari's own start hides the first page it opens, so that one is taken again.
for (const [name, path] of [['sources', Pages.sources], ...Object.entries(Pages)]) {
  askedAt = 0;
  simctl('openurl', phone, `http://localhost:${Port}${path}`);
  const signal = AbortSignal.timeout(PageMs);
  while (!askedAt || Date.now() - askedAt < QuietMs) await wait(200, undefined, { signal });
  const picture = fileURLToPath(new URL(`../${output}/${name}.png`, import.meta.url));
  simctl('io', phone, 'screenshot', picture);
  console.log(picture);
}
process.exit();
