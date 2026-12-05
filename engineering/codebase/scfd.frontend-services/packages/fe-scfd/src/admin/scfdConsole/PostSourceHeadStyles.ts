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
 *
 * The banner, the tabs and the filter bar form one sticky stack, spaced by the rule in the conventions' `bannerCard.md`
 * § Sticky stack spacing: the tab row ends at its own border, with no band under it, so the body starts right at that
 * border; a filter bar keeps 12px above and below its controls inside its own fill, the same at rest and while stuck;
 * a tab with no filter bar takes the 20px under the tabs as its own top padding, which scrolls away with it.
 */

import type { FilterSummaryLabels } from '@wow-two-beta/fe/presentation/forms';

/** The drawn height of the tab row alone; the filter bars stick under it on a phone. */
export const PostSourceTabsHeightVar = '--source-tabs-height';

/** The drawn height of the open tab's filter bar; the `N new` pill sticks under it. */
export const PostSourceFilterHeightVar = '--source-filter-height';

/** Marks a tab's filter bar, so `PostSourcePanel` measures it for the `N new` pill. */
export const PostSourceFilterBarAttribute = 'data-source-filter-bar';

/**
 * The page, the tabs' root around the layout: while locked it takes the height the layout's column leaves it, so the
 * layout inside it can fill that height.
 */
export const postSourcePageClass = 'min-w-0 in-data-page-locked:min-h-0 in-data-page-locked:flex-1';

/**
 * The layout's root: a column 20px apart, which spaces the head from the body and, on a phone, where the head's box
 * dissolves, the banner from the tab row.
 */
export const postSourceLayoutClass = 'flex min-w-0 flex-col gap-5';

/** The locked head: the banner card over the tabs. On a phone its box dissolves. */
export const postSourceHeadClass = 'flex min-w-0 flex-col gap-5 phone:contents';

/**
 * The tab row: in the locked head from tablets up; on a phone it sticks on its own, on the page background. It ends at
 * the tab strip's border, with no padding under it, as a band there would stick with it and cover the rows beneath.
 * The 12px above it fills the gap to the app bar while it is stuck.
 */
export const postSourceTabsHeadClass =
  'phone:sticky phone:top-0 phone:z-sticky phone:-mt-3 phone:pt-3 phone:bg-background phone:surface-ambient';

/**
 * The layout's body, the open tab's scroll region while locked. It starts right at the tab row's border, its margin
 * cancelling the root's 20px gap, so nothing between the tabs and the tab's content stays put while it scrolls. It
 * reaches 4px past the column on each side, padded back, so focus rings at the edges are not clipped. It keeps no top
 * padding: a sticky child pins at a scroller's padding edge, so a top padding would show rows passing above the
 * filter bar.
 */
export const postSourceBodyClass =
  'min-w-0 -mt-5 in-data-page-locked:-mx-1 in-data-page-locked:px-1 in-data-page-locked:overscroll-y-contain';

/**
 * The open tab's panel, the body's one child. A tab with no filter bar starts 20px under the tabs, a padding that
 * scrolls away with it; a tab whose filter bar (`data-source-filter-bar`) comes first starts at the border, since the
 * bar holds its own space. While locked it keeps the console's 40px page end (`AppLayout`'s `pb-10`, dropped while
 * locked) inside the body, above the frame's own end padding there. It sits on the panel, not in the layout's
 * `bodyClass`: there a base `pb-10` merges with the frame's `sm:pb-6 xl:pb-8` end padding and loses to them.
 */
export const postSourceRegionClass = 'min-w-0 pt-5 has-[[data-source-filter-bar]]:pt-0 in-data-page-locked:pb-10';

/**
 * A tab's filter bar, the first thing in its tab. From tablets up it starts at the body's top edge and sticks there
 * at once; on a phone it sticks right under the tab row's border. It keeps 12px above and 12px below its controls
 * inside its own fill, so the gap is the same at rest and while stuck, and its margin cancels the tab column's 16px
 * gap, so the first row starts right under that fill. It is a size container (`@container`), so the filter summary in
 * it reads `12 / 88` once the bar is under 300px wide.
 */
export const postSourceFilterBarClass =
  '@container sticky top-0 phone:top-(--source-tabs-height) z-sticky -mb-4 py-3 bg-background surface-ambient';

/** A tab's filter summary words: SCFD's `12 of 88` count; the clear and filters names stay the SDK's. */
export const postSourceFilterSummaryLabels: FilterSummaryLabels = { match: '{matched} of {total}' };

/**
 * The `N new` pill: sticks under the open tab's filter bar instead of behind it (under the tab row too on a phone).
 * Marked important, as it overrides the pill's own `top-2`.
 */
export const postSourceNewItemsClass =
  'top-[calc(var(--source-filter-height,0px)+0.5rem)]! phone:top-[calc(var(--source-tabs-height,0px)+var(--source-filter-height,0px)+0.5rem)]!';
