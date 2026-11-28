/**
 * The source page's head, on the fe sdk's `LockedHeadLayout`.
 *
 * From tablets up the layout locks the page: it fills the frame's main region, so main never scrolls, and the open tab
 * scrolls in the layout's body under the banner card and the tabs. The head never moves and paints no fill. While a
 * page is locked, main carries `data-page-locked`, so the classes below key on it (`in-data-page-locked:`) rather than
 * on a breakpoint: they hold exactly while the frame locks the page, and the page column needs no measuring.
 *
 * On a phone the page scrolls in main as before: the head's box dissolves (`phone:contents`), the banner scrolls away,
 * and the tab row sticks under the app bar on the page background.
 *
 * A tab's filter bar sticks at the top of the body from tablets up, where it starts, so it never moves either; on a
 * phone it sticks under the tab row. It keeps the page background, as rows scroll under it. The classes are written
 * out whole: Tailwind reads them from the built package.
 */

import type { FilterSummaryLabels } from '@wow-two-beta/fe/presentation/forms';

/** The drawn height of the tab row alone; the filter bars stick under it on a phone. */
export const SourceTabsHeightVar = '--source-tabs-height';

/** The drawn height of the open tab's filter bar; the `N new` pill sticks under it. */
export const SourceFilterHeightVar = '--source-filter-height';

/** Marks a tab's filter bar, so `SourcePanel` measures it for the `N new` pill. */
export const SourceFilterBarAttribute = 'data-source-filter-bar';

/**
 * The page, the tabs' root around the layout: while locked it takes the height the layout's column leaves it, so the
 * layout inside it can fill that height.
 */
export const sourcePageClass = 'min-w-0 in-data-page-locked:min-h-0 in-data-page-locked:flex-1';

/** The layout's root: the head over the body, 20px apart, locked or not. */
export const sourceLayoutClass = 'flex min-w-0 flex-col gap-5';

/** The locked head: the banner card over the tabs. On a phone its box dissolves. */
export const sourceHeadClass = 'flex min-w-0 flex-col gap-5 phone:contents';

/** The tab row: in the locked head from tablets up; on a phone it sticks on its own, on the page background. */
export const sourceTabsHeadClass =
  'phone:sticky phone:top-0 phone:z-sticky phone:-mt-3 phone:-mb-5 phone:pt-3 phone:pb-5 phone:bg-background phone:surface-ambient';

/**
 * The layout's body, the open tab's scroll region while locked. It reaches 4px past the column on each side, padded
 * back, so focus rings at the edges are not clipped. It keeps no top padding: a sticky child pins at a scroller's
 * padding edge, so a top padding would show rows passing above the filter bar.
 */
export const sourceBodyClass =
  'min-w-0 in-data-page-locked:-mx-1 in-data-page-locked:px-1 in-data-page-locked:overscroll-y-contain';

/**
 * The open tab's panel, the body's one child. While locked it keeps the console's 40px page end (`AppLayout`'s `pb-10`,
 * dropped while locked) inside the body, above the frame's own end padding there. It sits on the panel, not in the
 * layout's `bodyClass`: there a base `pb-10` merges with the frame's `sm:pb-6 xl:pb-8` end padding and loses to them.
 */
export const sourceRegionClass = 'min-w-0 in-data-page-locked:pb-10';

/**
 * A tab's filter bar, the first thing in its tab. From tablets up it starts at the body's top edge and sticks there
 * at once, with 4px of its own above its controls for their focus rings; on a phone it sticks right under the tab row.
 * A 12px band below it, cancelled by a margin, keeps the rows from touching its controls while it is stuck. It is a
 * size container (`@container`), so the filter summary in it reads `12 / 88` once the bar is under 300px wide.
 */
export const sourceFilterBarClass =
  '@container sticky top-0 phone:top-(--source-tabs-height) not-phone:pt-1 z-sticky -mb-3 pb-3 bg-background surface-ambient';

/** A tab's filter summary words: SCFD's `12 of 88` count; the clear and filters names stay the SDK's. */
export const sourceFilterSummaryLabels: FilterSummaryLabels = { match: '{matched} of {total}' };

/**
 * The `N new` pill: sticks under the open tab's filter bar instead of behind it (under the tab row too on a phone).
 * Marked important, as it overrides the pill's own `top-2`.
 */
export const sourceNewItemsClass =
  'top-[calc(var(--source-filter-height,0px)+0.5rem)]! phone:top-[calc(var(--source-tabs-height,0px)+var(--source-filter-height,0px)+0.5rem)]!';
