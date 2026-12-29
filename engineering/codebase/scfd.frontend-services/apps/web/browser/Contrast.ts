import type { Locator, Page } from '@playwright/test';

/** Measuring how well words read on what is really drawn behind them: fades, blurs and photos included. */

/** A part of the screen, such as one line of words, in the page's own pixels. */
interface Box {
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

/** Words or an icon: where they are drawn, in which CSS colour, and how much of it their boxes' opacity leaves. */
interface Ink {
  readonly boxes: readonly Box[];
  readonly color: string;
  readonly opacity: number;
}

/** The least contrast of each ink on the page as `shot`, taken without the inks, over all but `spared` of its pixels. */
const leastOf = (page: Page, shot: string, inks: readonly Ink[], spared: number) =>
  page.evaluate(
    async ([ground, all, share]) => {
      const image = await createImageBitmap(await (await fetch(`data:image/png;base64,${ground}`)).blob());
      const context = new OffscreenCanvas(image.width, image.height).getContext('2d', { willReadFrequently: true })!;
      context.drawImage(image, 0, 0);
      const swatch = new OffscreenCanvas(1, 1).getContext('2d', { willReadFrequently: true })!;
      const part = (byte: number) => (byte <= 10.31475 ? byte / 3294.6 : ((byte / 255 + 0.055) / 1.055) ** 2.4);
      const light = (rgb: readonly number[]) =>
        0.2126 * part(rgb[0]!) + 0.7152 * part(rgb[1]!) + 0.0722 * part(rgb[2]!);
      return all.map(({ boxes, color, opacity }) => {
        swatch.clearRect(0, 0, 1, 1);
        swatch.fillStyle = color;
        swatch.fillRect(0, 0, 1, 1);
        const [red, green, blue, alpha] = swatch.getImageData(0, 0, 1, 1).data;
        const cover = (alpha! / 255) * opacity;
        const ratios: number[] = [];
        for (const { x, y, width, height } of boxes) {
          const { data } = context.getImageData(x, y, width, height);
          for (let at = 0; at < data.length; at += 4) {
            const behind = [data[at]!, data[at + 1]!, data[at + 2]!];
            const ink = [red!, green!, blue!].map((byte, index) => byte * cover + behind[index]! * (1 - cover));
            const [one, other] = [light(behind), light(ink)];
            ratios.push((Math.max(one, other) + 0.05) / (Math.min(one, other) + 0.05));
          }
        }
        return ratios.sort((one, other) => one - other)[Math.floor(ratios.length * share)] ?? Infinity;
      });
    },
    [shot, inks, spared] as const,
  );

/** Takes the screen while a style sheet of `css` hides the inks. */
async function shootWithout(page: Page, css: string) {
  const sheet = await page.addStyleTag({ content: `*, *::before, *::after { transition: none !important; } ${css}` });
  const shot = await page.screenshot({ scale: 'css', animations: 'disabled' });
  await sheet.evaluate((element) => (element as Element).remove());
  return shot.toString('base64');
}

/** The least contrast between the words of `target` and what lies behind them, over every pixel of their lines. */
export async function leastContrast(target: Locator): Promise<number> {
  await target.scrollIntoViewIfNeeded();
  const ink = await target.evaluate((element) => {
    const words = document.createRange();
    words.selectNodeContents(element);
    const clip = element.getBoundingClientRect();
    const boxes = [...words.getClientRects()]
      .map((line) => {
        const [x, y] = [Math.ceil(line.left), Math.ceil(line.top)];
        return { x, y, width: Math.floor(line.right) - x, height: Math.floor(line.bottom) - y };
      })
      .filter((line) => line.width > 0 && line.height > 0 && line.y + line.height <= Math.ceil(clip.bottom) + 1);
    let opacity = 1;
    for (let node: Element | null = element; node; node = node.parentElement)
      opacity *= Number(getComputedStyle(node).opacity);
    return { boxes, color: getComputedStyle(element).color, opacity };
  });
  const page = target.page();
  return (
    await leastOf(page, await shootWithout(page, '* { -webkit-text-fill-color: transparent !important; }'), [ink], 0)
  )[0]!;
}

/** Every shown text and lone icon on the screen: what it is, how it is drawn, and the contrast WCAG asks of it. */
function inksOf() {
  const Control = 'a[href], button, summary, [role=button], [role=tab], [role=menuitem], [role=option]';
  const everyHit = document.head.appendChild(document.createElement('style'));
  everyHit.textContent = '* { pointer-events: auto !important; }';
  const inks: { words: string; needs: number; boxes: Box[]; color: string; opacity: number }[] = [];
  type Edges = Pick<DOMRect, 'left' | 'top' | 'right' | 'bottom'>;
  /** What the boxes around an element leave of `edges`, or nothing when too little of it is on the screen. */
  const shownOf = (element: Element, edges: Edges) => {
    let { left, top, right, bottom } = edges;
    for (let node: Element | null = element; node && node !== document.documentElement; node = node.parentElement) {
      const style = getComputedStyle(node);
      if (style.display === 'inline' || style.display === 'contents') continue;
      if (style.overflowX === 'visible' && style.overflowY === 'visible') continue;
      const clip = node.getBoundingClientRect();
      [left, right] = [Math.max(left, clip.left), Math.min(right, clip.right)];
      [top, bottom] = [Math.max(top, clip.top), Math.min(bottom, clip.bottom)];
    }
    const [x, y] = [Math.ceil(Math.max(0, left)), Math.ceil(Math.max(0, top))];
    const [width, height] = [
      Math.floor(Math.min(innerWidth, right)) - x,
      Math.floor(Math.min(innerHeight, bottom)) - y,
    ];
    if (width < 3 || height < 3) return [];
    // Another box may lie over it, as a bar over a scrolled row or a dialog over the page.
    const hit = document.elementFromPoint(x + width / 2, y + height / 2);
    const isOnTop = !!hit && (element.contains(hit) || (hit.contains(element) && !hit.matches('html, body, #root')));
    return isOnTop ? [{ x, y, width, height }] : [];
  };
  const add = (element: Element, words: string, needs: number, color: string, all: readonly Edges[]) => {
    const boxes = all.flatMap((edges) => shownOf(element, edges));
    let opacity = 1;
    for (let node: Element | null = element; node; node = node.parentElement)
      opacity *= Number(getComputedStyle(node).opacity);
    // What rests at no opacity shows on hover or focus alone.
    if (boxes.length && opacity > 0.01) inks.push({ words, needs, boxes, color, opacity });
  };
  const layers = '[role=dialog], [role=alertdialog], [role=menu], [role=listbox]';
  const root = [...document.querySelectorAll(layers)].at(-1) ?? document.body;
  for (const element of root.querySelectorAll('*')) {
    if (element.closest('[inert], :disabled, [aria-disabled="true"], [data-disabled], script, style')) continue;
    if (element.closest('svg') && !element.matches('svg')) continue;
    const isPlain = getComputedStyle(element).display === 'contents';
    if (!isPlain && !element.checkVisibility({ visibilityProperty: true })) continue;
    const style = getComputedStyle(element);
    if (element.matches('svg')) {
      const control = element.closest(Control);
      const name = (control?.getAttribute('aria-label') ?? control?.textContent ?? '').trim().slice(0, 40);
      // An icon beside words repeats them, so only one that stands alone in a control has to read by itself.
      const hasWords = [...(control?.querySelectorAll('*') ?? [])].some(
        (part) =>
          part.getBoundingClientRect().width > 1 &&
          [...part.childNodes].some((node) => node.nodeType === 3 && node.textContent?.trim()),
      );
      const isInk = [...element.querySelectorAll('*'), element].some((part) =>
        [getComputedStyle(part).stroke, getComputedStyle(part).fill].includes(style.color),
      );
      if (control && !hasWords && isInk)
        add(element, `icon of "${name}"`, 3, style.color, [element.getBoundingClientRect()]);
      continue;
    }
    const isLarge =
      parseFloat(style.fontSize) >= 24 || (parseFloat(style.fontSize) >= 18.66 && Number(style.fontWeight) >= 700);
    if (element.matches('input:placeholder-shown, textarea:placeholder-shown')) {
      const words = `placeholder "${element.getAttribute('placeholder')}"`;
      const box = element.getBoundingClientRect();
      const line = { left: box.left + 8, right: box.right - 8, top: box.top + 8, bottom: box.bottom - 8 };
      add(element, words, 4.5, getComputedStyle(element, '::placeholder').color, [line]);
      continue;
    }
    const texts = [...element.childNodes].filter(
      (node) => node.nodeType === 3 && /[\p{L}\p{N}]/u.test(node.textContent!),
    );
    if (!texts.length) continue;
    const lines = texts.flatMap((text) => {
      const range = document.createRange();
      range.selectNodeContents(text);
      return [...range.getClientRects()];
    });
    const words = texts.map((text) => text.textContent!.trim()).join(' ');
    add(element, `"${words.replace(/\s+/g, ' ').slice(0, 40)}"`, isLarge ? 3 : 4.5, style.color, lines);
  }
  everyHit.remove();
  return inks;
}

/** The share of an ink's pixels that a pattern's dots or a line beside the words may take. */
const PatternShare = 0.02;

/** The words and lone icons on the screen that read worse than WCAG asks: 4.5:1, or 3:1 for a large text and an icon. */
export async function faintInks(page: Page): Promise<string[]> {
  const inks = await page.evaluate(inksOf);
  const shot = await shootWithout(
    page,
    '* { -webkit-text-fill-color: transparent !important; } svg { visibility: hidden !important; }',
  );
  const ratios = await leastOf(page, shot, inks, PatternShare);
  return inks.flatMap(({ words, needs }, at) =>
    ratios[at]! < needs ? [`${words} reads ${ratios[at]!.toFixed(2)}:1, needs ${needs}:1`] : [],
  );
}
