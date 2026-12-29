import type { Locator } from '@playwright/test';

/** Measuring how well words read on what is really drawn behind them: fades, blurs and photos included. */

/** The part of a screenshot that one line of words covers, in the page's own pixels. */
interface Line {
  readonly x: number;
  readonly y: number;
  readonly width: number;
  readonly height: number;
}

/** Takes the lines of `target` without its glyphs, on what lies behind them or filled with the words' own colour. */
async function shoot(target: Locator, lines: readonly Line[], isFilled: boolean) {
  await target.evaluate((element, filled) => {
    const { style } = element as HTMLElement;
    style.setProperty('-webkit-text-fill-color', 'transparent', 'important');
    if (filled) style.setProperty('background', 'currentColor', 'important');
  }, isFilled);
  const shots: string[] = [];
  for (const clip of lines)
    shots.push((await target.page().screenshot({ clip, scale: 'css', animations: 'disabled' })).toString('base64'));
  return shots;
}

/** The least contrast between the words of `target` and what lies behind them, over every pixel of their lines. */
export async function leastContrast(target: Locator): Promise<number> {
  await target.scrollIntoViewIfNeeded();
  const lines = await target.evaluate((element) => {
    const words = document.createRange();
    words.selectNodeContents(element);
    const clip = element.getBoundingClientRect();
    return [...words.getClientRects()]
      .map((line) => {
        const [x, y] = [Math.ceil(line.left), Math.ceil(line.top)];
        return { x, y, width: Math.floor(line.right) - x, height: Math.floor(line.bottom) - y };
      })
      .filter((line) => line.width > 0 && line.height > 0 && line.y + line.height <= Math.ceil(clip.bottom) + 1);
  });
  const style = await target.getAttribute('style');
  const behind = await shoot(target, lines, false);
  const filled = await shoot(target, lines, true);
  return target.evaluate(
    async (element, [before, grounds, inks]) => {
      if (before === null) element.removeAttribute('style');
      else element.setAttribute('style', before);
      const luminances = async (shot: string) => {
        const image = await createImageBitmap(await (await fetch(`data:image/png;base64,${shot}`)).blob());
        const context = new OffscreenCanvas(image.width, image.height).getContext('2d')!;
        context.drawImage(image, 0, 0);
        const { data } = context.getImageData(0, 0, image.width, image.height);
        const part = (byte: number) => (byte <= 10.31475 ? byte / 3294.6 : ((byte / 255 + 0.055) / 1.055) ** 2.4);
        return Array.from(
          { length: data.length / 4 },
          (_, at) =>
            0.2126 * part(data[at * 4]!) + 0.7152 * part(data[at * 4 + 1]!) + 0.0722 * part(data[at * 4 + 2]!),
        );
      };
      let least = Infinity;
      for (const [index, shot] of grounds.entries()) {
        const [ground, ink] = await Promise.all([luminances(shot), luminances(inks[index]!)]);
        for (const [at, light] of ground.entries())
          least = Math.min(least, (Math.max(light, ink[at]!) + 0.05) / (Math.min(light, ink[at]!) + 0.05));
      }
      return least;
    },
    [style, behind, filled] as const,
  );
}
