/** The source page's head, on the fe sdk's `LockedHeadLayout`; `data-page-locked` keys its classes. */

import type { FilterSummaryLabels } from '@wod-sdk-beta/fe/presentation/forms';
import { consoleTable } from './ConsoleLanguage';

/** The drawn height of the tab row alone; the filter bars stick under it on a phone. */
export const ContentSourceTabsHeightVar = '--source-tabs-height';

/** The drawn height of the open tab's filter bar; the `N new` pill sticks under it. */
export const ContentSourceFilterHeightVar = '--source-filter-height';

/** Marks a tab's filter bar, so `ContentSourcePanel` measures it for the `N new` pill. */
export const ContentSourceFilterBarAttribute = 'data-source-filter-bar';

/** The tabs' root around the layout: while locked it takes the height the layout's column leaves it. */
export const contentSourcePageClass = 'min-w-0 in-data-page-locked:min-h-0 in-data-page-locked:flex-1';

/** The layout's root: a column 20px apart, spacing the head from the body. */
export const contentSourceLayoutClass = 'flex min-w-0 flex-col gap-5';

/** The locked head: the banner card over the tabs. On a phone its box dissolves. */
export const contentSourceHeadClass = 'flex min-w-0 flex-col gap-5 phone:contents';

/** The tab row: in the locked head from tablets up; on a phone it sticks on its own, under the app bar. */
export const contentSourceTabsHeadClass =
  'phone:sticky phone:top-0 phone:z-sticky phone:-mt-3 phone:pt-3 phone:bg-background phone:surface-ambient';

/** The layout's body, the open tab's scroll region while locked; it starts at the tab row's border. */
export const contentSourceBodyClass =
  'min-w-0 -mt-5 in-data-page-locked:-mx-1 in-data-page-locked:px-1 in-data-page-locked:overscroll-y-contain';

/** The open tab's panel, the body's one child; its top padding depends on a filter bar coming first. */
export const contentSourceRegionClass = 'min-w-0 pt-5 has-[[data-source-filter-bar]]:pt-0 in-data-page-locked:pb-10';

/** A tab's filter bar, the first thing in its tab: it sticks at the body's top, or under the tab row on a phone. */
export const contentSourceFilterBarClass =
  '@container sticky top-0 phone:top-(--source-tabs-height) z-sticky -mb-4 py-3 bg-background surface-ambient ' +
  // Between the two 3.5rem bars of a phone's frame, so an open panel scrolls inside itself.
  'phone:flex phone:max-h-[calc(100dvh-var(--source-tabs-height)-7rem-env(safe-area-inset-top,0px)-env(safe-area-inset-bottom,0px))] phone:flex-col';

/** A tab's filter summary words: SCFD's `12 of 88` count; the clear and filters names stay the SDK's. */
export const contentSourceFilterSummaryLabels: FilterSummaryLabels = consoleTable(
  (texts) => texts.sources.filterSummary,
);

/** The `N new` pill: sticks under the open tab's filter bar, marked important over the pill's own `top-2`. */
export const contentSourceNewItemsClass =
  'top-[calc(var(--source-filter-height,0px)+0.5rem)]! phone:top-[calc(var(--source-tabs-height,0px)+var(--source-filter-height,0px)+0.5rem)]!';
