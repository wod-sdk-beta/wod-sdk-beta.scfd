import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { TemporalCodecs } from '@wod-sdk-beta/fe/foundation/datetime';
import { HeatmapCalendarGridTone, type HeatmapCalendarGridCell } from '@wod-sdk-beta/fe/presentation/display';
import { afterEach, describe, expect, it } from 'vitest';
import { h } from 'vue';
import {
  CalendarHeatmap,
  type CalendarHeatmapDate,
  type CalendarHeatmapTooltipProps,
} from '../src/to-extract/presentation/display/calendarHeatmap';

/** A cell with one extra field, the way a caller carries its card's data. */
interface NoteCell extends HeatmapCalendarGridCell {
  readonly notes: readonly string[];
}

function dateOf(day: string): CalendarHeatmapDate {
  const decoded = TemporalCodecs.plainDate.decode(day);
  if (!decoded.ok) throw new Error(day);
  return decoded.value;
}

const cells: NoteCell[] = [
  {
    date: dateOf('2026-11-03'),
    tone: HeatmapCalendarGridTone.Success,
    level: 2,
    label: 'Nov 3: 2 done',
    notes: ['2 done'],
  },
  {
    date: dateOf('2026-11-17'),
    tone: HeatmapCalendarGridTone.Danger,
    level: 3,
    label: 'Nov 17: 1 done, 1 failed',
    notes: ['1 done', '1 failed'],
  },
];

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

/** The grid over November 2026; with `withCard`, a card that lists the cell's notes and, on touch, a button. */
function mountGrid(withCard = true, onPick: (day: string) => void = () => {}) {
  const wrapper = mount(CalendarHeatmap<NoteCell>, {
    props: {
      cells,
      from: dateOf('2026-11-01'),
      to: dateOf('2026-11-30'),
      today: dateOf('2026-11-28'),
      selected: null,
      'aria-label': 'November',
    },
    slots: withCard
      ? {
          tooltip: ({ day, cell, isTouch }: CalendarHeatmapTooltipProps<NoteCell>) =>
            h('div', { 'data-card': day.toString(), 'data-touch': String(isTouch) }, [
              ...(cell?.notes ?? ['nothing']).map((note) => h('p', { 'data-note': '' }, note)),
              isTouch ? h('button', { type: 'button', onClick: () => onPick(day.toString()) }, 'Pick') : null,
            ]),
        }
      : {},
    attachTo: document.body,
  });
  wrappers.push(wrapper);
  return wrapper;
}

function cell(wrapper: VueWrapper, day: string): HTMLElement {
  return wrapper.get(`[data-date="${day}"]`).element as HTMLElement;
}

/** The shown card or tooltip, teleported to `<body>`. */
function tooltip(): HTMLElement | null {
  return document.body.querySelector<HTMLElement>('[role="tooltip"], [role="dialog"]');
}

function pointer(type: string, pointerType: string) {
  return new PointerEvent(type, { pointerType, bubbles: true });
}

/** A finger's tap: press, lift and leave, then the click the browser fires. */
async function tap(target: HTMLElement) {
  target.dispatchEvent(pointer('pointerdown', 'touch'));
  target.dispatchEvent(pointer('pointerup', 'touch'));
  target.dispatchEvent(new PointerEvent('pointerleave', { pointerType: 'touch' }));
  target.dispatchEvent(new MouseEvent('click', { bubbles: true }));
  await flushPromises();
}

describe('CalendarHeatmap', () => {
  it('keeps the SDK grid: a button per day named by its label, the today ring and one tab stop', () => {
    const wrapper = mountGrid();
    expect(wrapper.findAll('button[data-date]')).toHaveLength(30);
    expect(wrapper.get('[role="group"]').attributes('aria-label')).toBe('November');
    expect(cell(wrapper, '2026-11-17').getAttribute('aria-label')).toBe('Nov 17: 1 done, 1 failed');
    expect(cell(wrapper, '2026-11-28').getAttribute('aria-current')).toBe('date');
    expect(wrapper.findAll('button[data-date][tabindex="0"]').map((day) => day.attributes('data-date'))).toEqual([
      '2026-11-28',
    ]);
  });

  it('shows the label as the tooltip when no card is given', async () => {
    const wrapper = mountGrid(false);
    cell(wrapper, '2026-11-03').dispatchEvent(new PointerEvent('pointerenter', { pointerType: 'mouse' }));
    await flushPromises();
    expect(tooltip()?.getAttribute('role')).toBe('tooltip');
    expect(tooltip()?.textContent?.trim()).toBe('Nov 3: 2 done');
    expect(document.body.querySelector('[data-calendar-card]')).toBeNull();
  });

  it('chooses a tapped day when no card is given, as the SDK grid does', async () => {
    const wrapper = mountGrid(false);
    await tap(cell(wrapper, '2026-11-17'));
    expect(String(wrapper.emitted('select')![0]![0])).toBe('2026-11-17');
    expect(tooltip()?.textContent?.trim()).toBe('Nov 17: 1 done, 1 failed');
  });

  it('shows the card on hover or focus and chooses the day on a click, under a mouse', async () => {
    const wrapper = mountGrid();
    const day = cell(wrapper, '2026-11-17');
    day.dispatchEvent(new PointerEvent('pointerenter', { pointerType: 'mouse' }));
    await flushPromises();
    const card = tooltip()!;
    expect(card.getAttribute('role')).toBe('tooltip');
    expect(card.getAttribute('data-calendar-card')).toBe('pointer');
    expect([...card.querySelectorAll('[data-note]')].map((note) => note.textContent)).toEqual(['1 done', '1 failed']);
    expect(card.querySelector('[data-touch]')?.getAttribute('data-touch')).toBe('false');
    expect(card.querySelector('button')).toBeNull();

    day.dispatchEvent(pointer('pointerdown', 'mouse'));
    day.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    await flushPromises();
    expect(String(wrapper.emitted('select')![0]![0])).toBe('2026-11-17');

    day.dispatchEvent(new PointerEvent('pointerleave', { pointerType: 'mouse' }));
    await flushPromises();
    expect(tooltip()).toBeNull();
    await wrapper.get('[data-date="2026-11-03"]').trigger('focus');
    expect(tooltip()?.querySelector('[data-card]')?.getAttribute('data-card')).toBe('2026-11-03');
  });

  it('shows the card held open on a tap and chooses nothing, so the card’s own button acts', async () => {
    const picked: string[] = [];
    const wrapper = mountGrid(true, (day) => picked.push(day));
    const day = cell(wrapper, '2026-11-17');
    day.focus();
    await tap(day);
    expect(wrapper.emitted('select')).toBeUndefined();
    const card = tooltip()!;
    expect(card.getAttribute('role')).toBe('dialog');
    expect(card.getAttribute('aria-label')).toBe('Nov 17: 1 done, 1 failed');
    expect(card.getAttribute('data-calendar-card')).toBe('touch');
    expect(card.querySelector('[data-touch]')?.getAttribute('data-touch')).toBe('true');

    const button = card.querySelector('button')!;
    button.dispatchEvent(pointer('pointerdown', 'touch'));
    button.focus();
    await flushPromises();
    expect(tooltip()).not.toBeNull();
    button.click();
    expect(picked).toEqual(['2026-11-17']);
    expect(wrapper.emitted('select')).toBeUndefined();
  });

  it('moves the held card to another tapped day and hides it on a tap outside or on Escape', async () => {
    const wrapper = mountGrid();
    await tap(cell(wrapper, '2026-11-17'));
    await tap(cell(wrapper, '2026-11-03'));
    expect(tooltip()?.querySelector('[data-card]')?.getAttribute('data-card')).toBe('2026-11-03');
    expect(document.body.querySelectorAll('[data-calendar-card]')).toHaveLength(1);

    document.body.dispatchEvent(pointer('pointerdown', 'touch'));
    await flushPromises();
    expect(tooltip()).toBeNull();

    await tap(cell(wrapper, '2026-11-03'));
    expect(tooltip()).not.toBeNull();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await flushPromises();
    expect(tooltip()).toBeNull();
    expect(wrapper.emitted('select')).toBeUndefined();
  });

  it('chooses the day by keyboard with the card shown, and moves the tab stop by arrows', async () => {
    const wrapper = mountGrid();
    const day = wrapper.get('[data-date="2026-11-28"]');
    await day.trigger('focus');
    expect(tooltip()?.getAttribute('role')).toBe('tooltip');
    await day.trigger('keydown', { key: 'ArrowLeft' });
    await flushPromises();
    expect(wrapper.get('[data-date="2026-11-21"]').attributes('tabindex')).toBe('0');
    await wrapper.get('[data-date="2026-11-21"]').trigger('click');
    expect(String(wrapper.emitted('select')![0]![0])).toBe('2026-11-21');
  });

  it('scrolls to the newest week once the days of a longer range are drawn', async () => {
    const wrapper = mountGrid();
    const scroller = wrapper.get('[tabindex="-1"]').element as HTMLElement;
    Object.defineProperty(scroller, 'scrollWidth', { get: () => scroller.querySelectorAll('[data-date]').length });
    await wrapper.setProps({ from: dateOf('2026-10-01') });
    await flushPromises();
    expect(scroller.scrollLeft).toBe(61);
  });
});
