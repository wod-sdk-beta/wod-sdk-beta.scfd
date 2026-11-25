/**
 * Hit areas under a coarse pointer: a finger needs a 44 x 44px target on a phone or a tablet, a mouse keeps the compact
 * look. The SDK sizes its small controls the same way (`pointer-coarse:min-h-11`, `pointer-coarse:size-11`) and has no
 * hit-area utility, so the classes live here, in one place. Tailwind reads them from the built package.
 */

/** A standalone text link, or a link that wraps a pill: a row at least 44px high with its content centred. */
export const touchLinkClass = 'pointer-coarse:inline-flex pointer-coarse:min-h-11 pointer-coarse:items-center';

/** A one-line link or label that truncates, so it cannot be a flex box: padding lifts a `text-sm` line to 44px. */
export const touchLineClass = 'pointer-coarse:py-3';

/** A pill with its own tab stop, or a small button: at least 44px both ways, its content centred. */
export const touchTargetClass = 'pointer-coarse:min-h-11 pointer-coarse:min-w-11 pointer-coarse:justify-center';

/** A block link that already fills its row, such as a card title: at least 44px high. */
export const touchHeightClass = 'pointer-coarse:min-h-11';

/** A round icon control with a fixed square size, such as the carousel arrows. */
export const touchSquareClass = 'pointer-coarse:size-11';
