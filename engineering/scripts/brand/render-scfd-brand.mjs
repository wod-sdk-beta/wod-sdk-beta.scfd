// Exports the SCFD artwork from the SVG masters: the product icons as self-contained SVGs with each theme's fills
// written in, and every raster rendered in Playwright Chromium at its repository path and pixel size.
// Usage: node render-scfd-brand.mjs <repo> <out-root>; each file lands at <out-root>/<its repository path>.
import { createRequire } from 'node:module';
import { mkdirSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';

const [repo, outRoot] = process.argv.slice(2);
if (!repo || !outRoot) {
  console.error('Usage: node render-scfd-brand.mjs <repo> <out-root>');
  process.exit(2);
}

const web = 'engineering/codebase/harvest.frontend-services/apps/web';
const { chromium } = createRequire(join(repo, web, 'package.json'))('@playwright/test');

const masters = {
  symbol: `${web}/src/presentation/console/assets/scfd-symbol.svg`,
  lockup: `${web}/src/presentation/console/assets/scfd-lockup.svg`,
  favicon: `${web}/public/favicon.svg`,
};
const read = (master) => readFileSync(join(repo, masters[master]), 'utf8');

// Palettes: the SVG fill falls back to the light one; the host sets the dark one through the two custom properties.
const light = '';
const dark = '--scfd-ink:#F5FCF9;--scfd-accent:#67E1AB';

// Inline, as the console draws it: the host's custom properties pick the palette.
const inline = (master, width, height, palette, at = [0, 0]) =>
  `<div style="position:absolute;left:${at[0]}px;top:${at[1]}px;${palette}">` +
  read(master).replace('<svg ', `<svg width="${width}" height="${height}" `) +
  '</div>';

// As an image, as a browser tab draws a favicon: the file's own prefers-color-scheme block picks the palette.
const image = (master, size) =>
  `<img src="data:image/svg+xml;base64,${Buffer.from(read(master)).toString('base64')}" ` +
  `width="${size}" height="${size}" style="position:absolute;left:0;top:0">`;

// A product icon: the master's geometry unchanged, its style block dropped and each class replaced by the theme's
// fill, so the file reads the same in any host and never consults prefers-color-scheme or a custom property.
const fills = {
  light: { ink: '#23324F', accent: '#0D7350' },
  dark: { ink: '#F5FCF9', accent: '#67E1AB' },
};
const themed = (master, theme) => {
  const svg = read(master)
    .replace(/<style>[^<]*<\/style>/, '')
    .replace(/class="(ink|accent)"/g, (_, role) => `fill="${fills[theme][role]}"`);
  if (/<style|class=|var\(|<script|href=/.test(svg)) throw new Error(`${master} (${theme}) is not self-contained`);
  return svg;
};
const icons = [
  { file: 'product/brand/icons/short-colored-light.svg', svg: themed('symbol', 'light') },
  { file: 'product/brand/icons/short-colored-dark.svg', svg: themed('symbol', 'dark') },
  { file: 'product/brand/icons/full-colored-light.svg', svg: themed('lockup', 'light') },
  { file: 'product/brand/icons/full-colored-dark.svg', svg: themed('lockup', 'dark') },
];

const tile = (colour, width, height, top = 0) =>
  `<div style="position:absolute;left:0;top:${top}px;width:${width}px;height:${height}px;background:${colour}"></div>`;

// The guide's review: the horizontal logo 28 px high and the standalone mark at 16, 20, 24 and 32 px, on both surfaces.
const reviewRow = (surface, palette, top) =>
  tile(surface, 460, 60, top) +
  inline('lockup', 119.67, 28, palette, [20, top + 16]) +
  [[16, 220, 22], [20, 275, 20], [24, 330, 18], [32, 387, 14]]
    .map(([size, x, y]) => inline('symbol', size, size, palette, [x, top + y]))
    .join('');

const exports = [
  { file: `${web}/public/favicon.png`, size: [256, 256], scheme: 'light', html: image('favicon', 256) },
  { file: `${web}/public/favicon-dark.png`, size: [256, 256], scheme: 'dark', html: image('favicon', 256) },
  {
    file: `${web}/public/apple-touch-icon.png`,
    size: [180, 180],
    opaque: true,
    html: tile('#182520', 180, 180) + inline('symbol', 144, 144, dark, [18, 18]),
  },
  {
    file: 'product/brand/review/scfd-review.png',
    size: [460, 120],
    opaque: true,
    html: reviewRow('#FFFFFF', light, 0) + reviewRow('#17231E', dark, 60),
  },
];

for (const { file, svg } of icons) {
  const out = join(outRoot, file);
  mkdirSync(dirname(out), { recursive: true });
  writeFileSync(out, svg);
  console.log(`${file}\tsvg\t${statSync(out).size} bytes`);
}

const browser = await chromium.launch();
try {
  for (const { file, size: [width, height], scheme = 'light', opaque = false, html } of exports) {
    const out = join(outRoot, file);
    mkdirSync(dirname(out), { recursive: true });
    const page = await browser.newPage({ viewport: { width, height }, deviceScaleFactor: 1, colorScheme: scheme });
    await page.setContent(
      '<!doctype html><html><head><style>svg{display:block}</style></head>' +
        `<body style="margin:0;background:transparent">${html}</body></html>`,
    );
    await page.screenshot({ path: out, omitBackground: !opaque, clip: { x: 0, y: 0, width, height } });
    await page.close();
    console.log(`${file}\t${width}x${height}\t${statSync(out).size} bytes`);
  }
} finally {
  await browser.close();
}
