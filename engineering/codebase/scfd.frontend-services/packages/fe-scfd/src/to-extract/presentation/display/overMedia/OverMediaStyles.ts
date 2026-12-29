import { SurfaceBlur } from '@wod-sdk-beta/fe/foundation/styles';

/** Contains the looks of what lies over a photo or a video: a dark wash and white content, the same in either theme. */
export const OverMediaStyle = {
  /** Draws a control: a light edge, and a darker wash under the pointer; `--control-shade` sets how dark (0.35). */
  Control:
    `border border-white/20 bg-[rgb(0_0_0/var(--control-shade,0.35))] text-white ${SurfaceBlur.Md} ` +
    'hover:bg-[rgb(0_0_0/calc(var(--control-shade,0.35)+0.2))]',
  /** Draws the place of a control that is missing: a dashed edge and dimmed content. */
  Missing: `border border-dashed border-white/30 bg-black/25 text-white/60 ${SurfaceBlur.Md}`,
  /** Draws a passive mark with no edge, such as a row of dots. */
  Mark: `bg-black/30 text-white ${SurfaceBlur.Md}`,
  /** Draws the fade behind text: at full strength until its top `2rem`, where it runs out. */
  Fade:
    `bg-gradient-to-t from-black/80 via-black/45 to-transparent ${SurfaceBlur.Xl} ` +
    '[-webkit-mask-image:linear-gradient(to_top,black_calc(100%_-_2rem),transparent)] ' +
    '[mask-image:linear-gradient(to_top,black_calc(100%_-_2rem),transparent)]',
} as const;

/** Holds a part back until its `MediaCard` is hovered or holds focus; it always shows where nothing can hover. */
export const MediaCardReveal =
  'opacity-0 transition-opacity group-hover/media-card:opacity-100 group-focus-within/media-card:opacity-100 ' +
  '[@media(hover:none)]:opacity-100';

/** Keeps a card's fade dark up to the top of its words until the card is `data-pictured`: its bare tile is pale. */
export const UnpicturedCardFade =
  'not-data-pictured:[&_:is([data-media-card-panel]>[aria-hidden],[data-media-fade])]:via-black/65 ' +
  'not-data-pictured:[&_:is([data-media-card-panel]>[aria-hidden],[data-media-fade])]:to-black/50';
