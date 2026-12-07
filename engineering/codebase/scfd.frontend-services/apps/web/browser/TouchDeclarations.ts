import type { ElementShot, ReachMiss } from './Probe';

/** A difference between the mouse and the touch run, or a reach miss, that the suite lets through, and why. */
export interface TouchAllowance {
  id: string;
  why: string;
  /**
   * The element that changes by its own styles (the origin), or the control that misses its reach; a reach miss also
   * names the box that scrolls sideways around it (`scroller`).
   */
  matches: (
    element: Pick<ElementShot, 'tag' | 'label' | 'role' | 'cls' | 'touchChange'> & { scroller?: string },
  ) => boolean;
  /** The styles it may change; none for a reach allowance. */
  props?: readonly string[];
  /** The value a changed style must take under touch, where the declaration names one: `44px`, never just bigger. */
  values?: Readonly<Record<string, string>>;
  kind: 'difference' | 'reach';
}

/** The class only the SDK's `SidebarMenuItem` and `SidebarMenuGroup` rows carry: their drawer touch height. */
export const SidebarRowClass = 'pointer-coarse:[[data-sidebar-drawer]_&]:h-11';

/**
 * The touch changes our components declare in their docs. Each element carries `data-touch-change` with the kind, so
 * the code, the doc and this list name the same thing.
 */
export const declared: readonly TouchAllowance[] = [
  {
    id: 'reveal',
    why: 'PostSourcePostsTab: under (hover: none) a card shows its image arrows and photo dots at rest',
    matches: (element) => element.touchChange === 'reveal',
    props: ['opacity'],
    kind: 'difference',
  },
  {
    id: 'dense',
    why: 'PostSourceRunsTab: the runs table is a dense list; in its card layout the targets sit 4px apart and keep a 24px reach each',
    matches: (element) => element.touchChange === 'dense',
    kind: 'reach',
  },
  {
    id: 'SDK fields',
    why: 'SDK text fields and select triggers are at least 44px tall with 16px text under touch (`InputStyles`), declared in `TextInput.spec.md`, `SearchInput.spec.md` and `SelectPicker.spec.md` § Touch; their content inherits the text size',
    matches: (element) =>
      (element.tag === 'input' || element.role === 'combobox') && /(^|\s)bg-field(\s|$)/.test(element.cls),
    props: ['min-height', 'font-size', 'line-height'],
    values: { 'min-height': '44px', 'font-size': '16px', 'line-height': '24px' },
    kind: 'difference',
  },
  {
    id: 'SDK sidebar dense',
    why: 'SDK sidebar list is dense (`SidebarMenu.spec.md` § Touch): rows sit 2px apart and keep a 36px vertical reach, above the 24px of WCAG 2.5.8',
    matches: (element) => element.tag === 'a' && element.cls.includes(SidebarRowClass),
    kind: 'reach',
  },
  {
    id: 'SDK scrolling tabs dense',
    why: 'SDK tabs in a list that scrolls sideways reach only their own height across it: the scroll box clips the hit area (`TabsGroupList.spec.md` § Touch, "dense, at least 24px")',
    matches: (element) => element.role === 'tab' && element.scroller === 'tablist',
    kind: 'reach',
  },
  {
    id: 'SDK compact filter summary',
    why: 'SDK FilterSummary with an actions slot gives each button a separate 36 × 44px target (`FilterSummary.spec.md` § Touch)',
    matches: (element) => element.tag === 'button' && element.touchChange === 'compact-filter-summary',
    kind: 'reach',
  },
];

/**
 * The size where the shell itself differs by input, declared in `responsive.md` § Screen classes: a screen under
 * 500px high with a coarse pointer is a phone, with a fine one it is not. Those sizes compare nothing between inputs.
 */
export const declaredDeviceClass = 'a short landscape screen with a coarse pointer is a phone (responsive.md)';

/** The allowance that lets an origin's changed styles through, if any. `element` is the touch-rules run's. */
export function allowanceFor(element: ElementShot, changed: readonly string[]): TouchAllowance | undefined {
  return declared.find(
    (allowance) =>
      allowance.kind === 'difference' &&
      allowance.matches(element) &&
      changed.every(
        (name) =>
          allowance.props?.includes(name) && (allowance.values?.[name] ?? element.style[name]) === element.style[name],
      ),
  );
}

/**
 * The allowance that lets a reach miss through, if any. A reach allowance marks a dense list: its controls need only
 * the central 24px square of their own (WCAG 2.5.8 by spacing), never less.
 */
export function reachAllowanceFor(miss: ReachMiss): TouchAllowance | undefined {
  if (!miss.core24) return undefined;
  return declared.find((allowance) => allowance.kind === 'reach' && allowance.matches(miss));
}
