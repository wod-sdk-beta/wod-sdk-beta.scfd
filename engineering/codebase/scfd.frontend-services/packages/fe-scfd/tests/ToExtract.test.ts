/// <reference types="vite/client" />
import { describe, expect, it } from 'vitest';

/** The staging folder bound for the shared frontend SDK: it must move out of the package as it is. */

const sources = import.meta.glob<string>('../src/**/*.{ts,vue}', { eager: true, query: '?raw', import: 'default' });
const manifests = import.meta.glob<string>('../package.json', { eager: true, query: '?raw', import: 'default' });
const manifest = JSON.parse(manifests['../package.json']!) as {
  exports: Record<string, Record<string, string>>;
  peerDependencies: Record<string, string>;
};

const Staged = '/src/to-extract/';

/** What the shared SDK takes as an optional peer of one subpath; this package installs it itself. */
const OptionalPeers = ['@microsoft/signalr'];

/** The public entries of the package, as its build takes them. */
const Entries = ['../src/admin/index.ts', '../src/contracts/index.ts', '../src/kit/index.ts'];

/** A module a file names: `from 'x'`, `import 'x'` or `import('x')`. */
const Specifier = /(?:\bfrom\s+|\bimport\s*\(?\s*)['"]([^'"]+)['"]/g;

/** The names of this product, as words or inside an identifier. */
const ProductWord =
  /\b(?:scfd|content[ _-]?sources?|pipelines?|publishers?|posts?|listings?|olx|afisha|telegram|instagram)\b/i;

/** Vue's own name for running a watcher after the page is drawn. */
const VueFlush = "flush: 'post'";

const staged = Object.entries(sources).filter(([path]) => path.includes(Staged));

/** Where a file's import leads, from the package's root; a bare name stays as it is. */
function targetOf(file: string, specifier: string) {
  return specifier.startsWith('.') ? new URL(specifier, new URL(file, 'file:///tests/')).pathname : specifier;
}

function targetsOf(file: string, code: string) {
  return [...code.matchAll(Specifier)].map((match) => targetOf(file, match[1]!));
}

/** Whether a file may move with this import: a neighbour in the folder, one of the package's peers or of the SDK's. */
function travels(target: string) {
  if (target.startsWith('/')) return target.startsWith(Staged);
  const peers = [...Object.keys(manifest.peerDependencies), ...OptionalPeers];
  return peers.some((peer) => target === peer || target.startsWith(`${peer}/`));
}

describe('the staging folder', () => {
  it('holds code', () => {
    expect(staged.length).toBeGreaterThan(0);
  });

  it('imports only its own files, the package’s peers and the SDK’s optional ones', () => {
    const strays = staged.flatMap(([file, code]) =>
      targetsOf(file, code)
        .filter((target) => !travels(target))
        .map((target) => `${file} -> ${target}`),
    );
    expect(strays).toEqual([]);
  });

  it('holds no product word', () => {
    const found = staged.flatMap(([file, code]) =>
      code
        .split('\n')
        .map((line) => line.replace(VueFlush, '').replace(/([a-z\d])([A-Z])/g, '$1 $2'))
        .filter((line) => ProductWord.test(line))
        .map((line) => `${file}: ${line.trim()}`),
    );
    expect(found).toEqual([]);
  });

  it('is not exported from the package', () => {
    const published = Object.values(manifest.exports).flatMap((target) => Object.values(target));
    expect(published.filter((path) => path.includes('to-extract'))).toEqual([]);
    for (const entry of Entries) {
      expect(targetsOf(entry, sources[entry]!).filter((target) => target.startsWith(Staged))).toEqual([]);
    }
    const passedOn = Object.entries(sources)
      .filter(([file]) => !file.includes(Staged))
      .filter(([, code]) => /^export\b[^;]*?from\s+['"][^'"]*to-extract/m.test(code));
    expect(passedOn.map(([file]) => file)).toEqual([]);
  });
});
