import type { ElementShot, ReachMiss } from './Probe';

/** A difference between the mouse and the touch run, or a reach miss, that the suite lets through, and why. */
export interface TouchAllowance {
  id: string;
  why: string;
  /** The element that changes by its own styles (the origin), or the control that misses its reach. */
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

/** The touch changes our components declare in their docs, each by its `data-touch-change` kind. */
export const declared: readonly TouchAllowance[] = [
  {
    id: 'reveal',
    why: 'ContentSourcePostsTab: under (hover: none) a card shows its image arrows and photo dots at rest',
    matches: (element) => element.touchChange === 'reveal',
    props: ['opacity'],
    kind: 'difference',
  },
  {
    id: 'filter-pills',
    why: 'ContentSourceFilterPills: under touch a pill grows to 36px, so its inset stays 4px (`frontend-guidelines.md` § Source page filters and activity)',
    matches: (element) => element.tag === 'button' && element.touchChange === 'filter-pills',
    props: ['min-height'],
    values: { 'min-height': '36px' },
    kind: 'difference',
  },
  {
    id: 'filter-pills track',
    why: 'ContentSourceFilterPills: under touch the track grows to 44px like the fields beside it (`frontend-guidelines.md` § Source page filters and activity)',
    matches: (element) => element.role === 'group' && element.touchChange === 'filter-pills',
    props: ['min-height'],
    values: { 'min-height': '44px' },
    kind: 'difference',
  },
  {
    id: 'dense',
    why: 'A dense list, whose targets keep a 24px reach each: the runs table as cards, the stage pills of a pipeline row, the posts of a subject, the links of an available source and the dates of a post row',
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

/** The size where the shell itself differs by input (`responsive.md` § Screen classes); it compares nothing. */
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

/** The allowance that lets a reach miss through, if any; a reach allowance marks a dense list. */
export function reachAllowanceFor(miss: ReachMiss): TouchAllowance | undefined {
  if (!miss.core24) return undefined;
  return declared.find((allowance) => allowance.kind === 'reach' && allowance.matches(miss));
}
