import { describe, expect, it } from 'vitest';
import {
  activityCellOf,
  activityCellsOf,
  activityDateOf,
  activityDayRangeOf,
  activityFiguresOf,
  activityLabelOf,
  activityLevelOf,
  activityTercilesOf,
  activityTotalsWords,
  activityWindowOf,
  utcTodayOf,
} from '../src/admin/scfdConsole/ContentSourceActivityCells';
import type { ContentSourceDayActivityModel } from '../src/contracts';

/** A summary day: its runs per stage, failed runs and new posts. */
function dayOf(
  day: string,
  runs: ContentSourceDayActivityModel['runs'] = {},
  failed = 0,
  newPosts = 0,
): ContentSourceDayActivityModel {
  return { day, runs, failed, newPosts };
}

const today = utcTodayOf(new Date('2026-11-28T23:30:00Z'));
const window = activityWindowOf(today, []);

describe('the activity window', () => {
  it('ends on today in UTC and spans the summary’s 371 days', () => {
    expect(utcTodayOf(new Date('2026-11-28T23:59:59-05:00')).toString()).toBe('2026-11-29');
    expect(window.to.toString()).toBe('2026-11-28');
    expect(window.from.toString()).toBe('2025-11-23');
    expect(activityCellsOf([], window)).toHaveLength(371);
  });

  it('starts on the first day with a run, a failure or a new post', () => {
    const quiet = dayOf('2026-01-10', { postPreviewCapture: 0 });
    for (const first of [
      dayOf('2026-03-04', { postFollowUpCapture: 1 }),
      dayOf('2026-03-04', {}, 1),
      dayOf('2026-03-04', {}, 0, 1),
    ]) {
      const range = activityWindowOf(today, [dayOf('2026-11-20', {}, 0, 3), quiet, first]);
      expect(range.from.toString()).toBe('2026-03-04');
      expect(range.to.toString()).toBe('2026-11-28');
      expect(activityTotalsWords([], range)).toBe('39 weeks · 0 runs · 0 new posts');
    }
  });

  it('keeps ten week columns for a source a day or two old, from a Monday', () => {
    const range = activityWindowOf(today, [dayOf('2026-11-27', { postPreviewCapture: 1 }, 0, 4)]);
    expect([range.from.toString(), range.from.dayOfWeek]).toEqual(['2026-09-21', 1]);
    expect(activityCellsOf([], range)).toHaveLength(9 * 7 + today.dayOfWeek);
    expect(activityTotalsWords([], range)).toBe('10 weeks · 0 runs · 0 new posts');
    // Early in a week the last column holds a day or two; the ten columns still read `10 weeks`.
    const monday = utcTodayOf(new Date('2026-11-23T09:00:00Z'));
    const early = activityWindowOf(monday, [dayOf('2026-11-23', {}, 0, 1)]);
    expect([early.from.toString(), activityTotalsWords([], early)]).toEqual([
      '2026-09-21',
      '10 weeks · 0 runs · 0 new posts',
    ]);
  });

  it('keeps the whole window when nothing in it was active', () => {
    const outside = [
      dayOf('2025-11-22', { postPreviewCapture: 9 }),
      dayOf('2026-11-29', {}, 0, 5),
      dayOf('2026-02-30', {}, 1),
      dayOf('2026-11-28'),
    ];
    expect(activityWindowOf(today, outside).from.toString()).toBe(window.from.toString());
  });

  it('turns a day into its UTC bounds and refuses a malformed or impossible one', () => {
    expect(activityDayRangeOf('2026-11-28')).toEqual({ from: '2026-11-28T00:00:00Z', to: '2026-11-29T00:00:00Z' });
    expect(activityDayRangeOf('2026-12-31')?.to).toBe('2027-01-01T00:00:00Z');
    for (const bad of [undefined, '', '2026-02-30', '28-11-2026', '2026-11-28T00:00:00Z'])
      expect(activityDayRangeOf(bad)).toBeUndefined();
    expect(activityDateOf('2026-11-28')?.toString()).toBe('2026-11-28');
  });
});

describe('a day’s tone and mark', () => {
  it('is danger with a cross when a run failed, success when every run succeeded, and empty with nothing', () => {
    const date = today;
    const failed = activityCellOf(date, dayOf('2026-11-28', { postPreviewCapture: 2 }, 1, 4), undefined);
    expect(failed).toMatchObject({ tone: 'danger', mark: 'cross' });
    const clean = activityCellOf(date, dayOf('2026-11-28', { postFollowUpCapture: 2 }), undefined);
    expect(clean).toMatchObject({ tone: 'success', level: 1 });
    expect(clean.mark).toBeUndefined();
    const empty = activityCellOf(date, dayOf('2026-11-28'), undefined);
    expect(empty).toEqual({ date, level: 0, label: '28 Nov', heading: '28 Nov', figures: [] });
  });

  it('shows a day with new posts but no run as the first success step, since a toneless day draws empty', () => {
    const cell = activityCellOf(today, dayOf('2026-11-28', {}, 0, 40), { first: 1, second: 2 });
    expect(cell).toMatchObject({ tone: 'success', level: 1, label: '28 Nov · +40 new' });
  });
});

describe('a day’s level', () => {
  const days = [
    dayOf('2026-11-01', { postPreviewCapture: 1 }, 0, 1),
    dayOf('2026-11-02', { postPreviewCapture: 1 }, 0, 2),
    dayOf('2026-11-03', { postPreviewCapture: 1 }, 0, 5),
    dayOf('2026-11-04', { postPreviewCapture: 1 }, 0, 8),
    dayOf('2026-11-05', { postPreviewCapture: 1 }, 0, 20),
    dayOf('2026-11-06', { postPreviewCapture: 1 }, 0, 40),
    dayOf('2026-11-07', { postContentProcessing: 3 }),
    dayOf('2026-11-08'),
  ];

  it('splits the days with new posts into terciles, ignoring the days without', () => {
    expect(activityTercilesOf(days)).toEqual({ first: 2, second: 8 });
    expect(activityTercilesOf([dayOf('2026-11-07', { postContentProcessing: 3 })])).toBeUndefined();
    expect(activityTercilesOf([dayOf('2026-11-01', {}, 0, 7)])).toEqual({ first: 7, second: 7 });
  });

  it('is 0 empty, 1 for runs without new posts and 2-4 by the terciles', () => {
    const terciles = activityTercilesOf(days);
    expect(days.map((day) => activityLevelOf(day, terciles))).toEqual([2, 2, 3, 3, 4, 4, 1, 0]);
    expect(activityLevelOf(dayOf('2026-11-09', {}, 1), terciles)).toBe(1);
  });
});

describe('a day’s label', () => {
  it('names the date, then each stage’s runs, failures and new posts, leaving out every zero', () => {
    expect(
      activityLabelOf(
        dayOf('2026-11-28', { postPreviewCapture: 3, postFollowUpCapture: 5, postContentProcessing: 10 }, 1, 40),
      ),
    ).toBe(
      '28 Nov · 3 post preview capture · 5 post followup capture · 10 post content processing · 1 failed · +40 new',
    );
    expect(activityLabelOf(dayOf('2026-11-28', { postContentProcessing: 2, postFollowUpCapture: 0 }))).toBe(
      '28 Nov · 2 post content processing',
    );
    expect(activityLabelOf(dayOf('2026-01-05'))).toBe('5 Jan');
  });
});

describe('a day’s card', () => {
  it('heads with the date, then one line per figure in the label’s order and words, leaving out every zero', () => {
    const day = dayOf(
      '2026-11-24',
      { postContentProcessing: 239, postPreviewCapture: 12, postFollowUpCapture: 26 },
      12,
      347,
    );
    expect(activityFiguresOf(day)).toEqual([
      { key: 'postPreviewCapture', count: '12', word: 'post preview capture' },
      { key: 'postFollowUpCapture', count: '26', word: 'post followup capture' },
      { key: 'postContentProcessing', count: '239', word: 'post content processing' },
      { key: 'failed', count: '12', word: 'failed' },
      { key: 'new', count: '+347', word: 'new' },
    ]);
    const cell = activityCellOf(today, day, undefined);
    expect(cell.heading).toBe('24 Nov');
    expect(cell.figures.map((figure) => `${figure.count} ${figure.word}`).join(' · ')).toBe(
      cell.label.replace('24 Nov · ', ''),
    );
    expect(activityFiguresOf(dayOf('2026-11-24', { postFollowUpCapture: 0, postContentProcessing: 2 }))).toEqual([
      { key: 'postContentProcessing', count: '2', word: 'post content processing' },
    ]);
    expect(activityFiguresOf(dayOf('2026-11-24'))).toEqual([]);
  });
});

describe('the cells', () => {
  it('fills every day of the window in order, leaving out summary days outside it', () => {
    const cells = activityCellsOf(
      [
        dayOf('2025-11-22', { postPreviewCapture: 9 }, 9, 9),
        dayOf('2025-11-23', { postPreviewCapture: 1 }),
        dayOf('2026-11-28', { postFollowUpCapture: 2 }, 1, 3),
        dayOf('2026-11-29', { postFollowUpCapture: 1 }),
      ],
      window,
    );
    expect(cells[0]).toMatchObject({ tone: 'success', level: 1, label: '23 Nov · 1 post preview capture' });
    expect(cells[0]!.date.toString()).toBe('2025-11-23');
    expect(cells.at(-1)).toMatchObject({ tone: 'danger', level: 2, mark: 'cross' });
    expect(cells.at(-1)!.date.toString()).toBe('2026-11-28');
    expect(cells[1]).toMatchObject({ level: 0, label: '24 Nov' });
    expect(cells.filter((cell) => cell.tone)).toHaveLength(2);
  });

  it('totals the window for the heading line', () => {
    const words = activityTotalsWords(
      [
        dayOf('2026-11-27', { postPreviewCapture: 2, postContentProcessing: 1 }, 1, 12),
        dayOf('2026-11-28', { postFollowUpCapture: 1 }, 0, 1),
      ],
      window,
    );
    expect(words).toBe('53 weeks · 4 runs · 1 failed · 13 new posts');
    expect(activityTotalsWords([], window)).toBe('53 weeks · 0 runs · 0 new posts');
    const busy = activityTotalsWords(
      [
        dayOf('2026-11-27', { postFollowUpCapture: 1200 }, 1500, 1901),
        dayOf('2026-11-28', { postContentProcessing: 1 }, 0, 1),
      ],
      window,
    );
    expect(busy).toBe('53 weeks · 1,201 runs · 1,500 failed · 1,902 new posts');
    const fortnight = { from: window.to.subtract({ days: 13 }), to: window.to };
    expect(activityTotalsWords([], fortnight)).toBe('2 weeks · 0 runs · 0 new posts');
  });
});
