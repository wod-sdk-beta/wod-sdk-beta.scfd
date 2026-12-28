import { createApp, h, type Component } from 'vue';
import ListingCardFacts from '../node_modules/@wod-sdk-beta/fe-scfd/dist/admin/scfdConsole/ListingCardFacts.vue.js';
import ToggleTileGrid from '../node_modules/@wod-sdk-beta/fe-scfd/dist/admin/scfdConsole/ToggleTileGrid.vue.js';

/** Draws a console part in a state the demo's data never shows, so its look can still be measured in a browser. */

const Parts = { ListingCardFacts, ToggleTileGrid } satisfies Record<string, Component>;

/** Mounts a part, alone, in a box of the given width over the loaded page; the box carries `data-harness`. */
export function show(part: keyof typeof Parts, props: Record<string, unknown>, width: number) {
  const box = document.body.appendChild(document.createElement('div'));
  box.dataset.harness = part;
  box.style.cssText = `position:fixed;top:0;left:0;z-index:2147483647;width:${width}px;background:var(--background)`;
  createApp({ render: () => h(Parts[part] as Component, props) }).mount(box);
}
