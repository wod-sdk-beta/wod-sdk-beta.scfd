<script setup lang="ts">
import lockup from '../console/assets/scfd-lockup.svg?raw';
import symbol from '../console/assets/scfd-symbol.svg?raw';

/** A path of the logo svg: its ink class, fill rule and outline. @internal */
const LogoPath = /<path class="(\w+)"(?: fill-rule="(\w+)")? d="([^"]+)"/g;

/**
 * The SCFD logo, drawn inline from the vector master: the Relay symbol and, unless `compact`, the lettering beside it.
 * The symbol is one element in one square frame in both forms, so the sidebar's rail and its open row draw it unmoved
 * and opening only reveals the lettering (shell.md § Bar). The root's height sizes both: the lettering's box is the
 * lockup's lettering at the symbol's scale and as tall as the symbol's frame, starting at the frame's right edge, so
 * the pair keeps the lockup's proportions and spacing. The root sets `--scfd-ink` and `--scfd-accent` per theme.
 */
defineOptions({ name: 'ScfdLogo' });
const props = defineProps<{ compact?: boolean }>();

/** Each `<path>` of an SVG source: its ink (`ink` or `accent`), its fill rule and its outline. */
function pathsOf(svg: string) {
  return [...svg.matchAll(LogoPath)].map(([, ink, rule, d]) => ({
    fill: `var(--scfd-${ink})`,
    rule: rule as 'evenodd' | undefined,
    d,
  }));
}

const symbolPaths = pathsOf(symbol);
const letteringPaths = pathsOf(lockup.slice(lockup.indexOf('<g id="lettering"')));
/** The lockup's lettering units: the symbol's 1,024 frame spans y -111.7 to 495.1 and ends at x -80 in them. */
const letteringBox = '-80 -111.7 1344 606.8';
</script>

<template>
  <span
    class="inline-flex shrink-0 [--scfd-accent:#0D7350] [--scfd-ink:#23324F] dark:[--scfd-accent:#67E1AB] dark:[--scfd-ink:#F5FCF9]"
  >
    <svg viewBox="0 0 1024 1024" width="28" height="28" class="scfd-symbol h-full w-auto" aria-hidden="true">
      <path v-for="path in symbolPaths" :key="path.fill" :d="path.d" :style="{ fill: path.fill }" />
    </svg>
    <svg
      v-if="!props.compact"
      :viewBox="letteringBox"
      width="62"
      height="28"
      class="h-full w-auto"
      role="img"
      aria-label="SCFD"
    >
      <path
        v-for="path in letteringPaths"
        :key="path.d"
        :d="path.d"
        :fill-rule="path.rule"
        :style="{ fill: path.fill }"
      />
    </svg>
  </span>
</template>
