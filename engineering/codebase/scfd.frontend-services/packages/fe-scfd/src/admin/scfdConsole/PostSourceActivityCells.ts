import { TemporalCodecs } from '@wow-two-beta/fe/foundation/datetime';
import {
  HeatmapCalendarGridMark,
  HeatmapCalendarGridTone,
  type HeatmapCalendarGridCell,
  type HeatmapCalendarGridLevel,
} from '@wow-two-beta/fe/presentation/display';
import type { PipelineStageKind, PostSourceDayActivityModel } from '../../contracts';
import { StageOrder, WorkLabels } from './PipelineActivity';
import { utcDayOf } from './PostSourceWords';
import { ActivityFigureKey } from './ActivityFigureKey';
import { DaysPerWeek, IsoDateLength } from './TimeUnits';

/** The groups the busy days are split into. @internal */
const TercileCount = 3;

/** The count of terciles that bounds the first one. @internal */
const FirstTercile = 1;

/** The count of terciles that bounds the second one. @internal */
const SecondTercile = 2;

/** The activity level of a day in the first tercile. @internal */
const LowLevel = 2;

/** The activity level of a day in the second tercile. @internal */
const MiddleLevel = 3;

/** The activity level of a day above the second tercile. @internal */
const HighLevel = 4;

/**
 * The Overview's activity grid rules: one cell per UTC day of the summary's window, which the SDK grid draws as is.
 * A day with a failed run is danger and carries a cross; a day whose runs all succeeded is success. The fill steps
 * follow the day's new posts: none on an empty day, the first step for runs without new posts, then the second to
 * fourth by the new-post terciles of the window's days with new posts. A day with new posts but no finished stage run
 * takes the first success step: the grid draws a toneless day empty, so it could not show that day at all otherwise.
 * Each cell also carries its day's card: the date as the heading, then one line per figure (`ActivityCell`).
 */

/** A calendar day as the SDK grid takes it. */
export type ActivityDate = HeatmapCalendarGridCell['date'];

/** The UTC days the summary's `days` cover, today included: 53 weeks (`PostSourceSummaryRules.Days`). */
export const PostSourceActivityDays = 371;

/** The grid's window: the summary's first day to today. */
export interface ActivityWindow {
  readonly from: ActivityDate;
  readonly to: ActivityDate;
}

/** One figure of a day, a line of its card: `3 post preview capture`, `1 failed`, `+40 new`. */
export interface ActivityFigure {
  /** What it counts: a stage's runs, the failed runs or the new posts. */
  readonly key: PipelineStageKind | ActivityFigureKey;
  /** The count as printed: `3`, `+40`. */
  readonly count: string;
  /** The words after the count: `post preview capture`, `failed`, `new`. */
  readonly word: string;
}

/** A day as a grid cell, with the lines of its card. */
export interface ActivityCell extends HeatmapCalendarGridCell {
  /** The card's heading line, the date: `28 Nov`. */
  readonly heading: string;
  /** The card's lines, one per figure in the label's order, every zero left out. */
  readonly figures: readonly ActivityFigure[];
}

/** The words of a day's card. */
export const ActivityCardWords = {
  /** The touch card's button, which opens the day as a click on it does. */
  Open: 'Open',
} as const;

/** The two new-post counts that close the first and second terciles; a day above the second is in the third. */
export interface ActivityTerciles {
  readonly first: number;
  readonly second: number;
}

/** Reads a `YYYY-MM-DD` day, or nothing for a malformed or impossible one (`2026-02-30`). */
export function activityDateOf(day: string | undefined): ActivityDate | undefined {
  if (!day) return undefined;
  const result = TemporalCodecs.plainDate.decode(day);
  return result.ok && result.value.toString() === day ? result.value : undefined;
}

/** Today as a UTC calendar day, the day the summary buckets runs and posts by. */
export function utcTodayOf(now: Date): ActivityDate {
  return activityDateOf(now.toISOString().slice(0, IsoDateLength))!;
}

/** The summary's window ending `today`: `PostSourceActivityDays` days, both ends included. */
export function activityWindowOf(today: ActivityDate): ActivityWindow {
  return { from: today.subtract({ days: PostSourceActivityDays - 1 }), to: today };
}

/** A UTC day's bounds as the half-open `[from, to)` instants the source runs read takes. */
export function activityDayRangeOf(
  day: string | undefined,
): { readonly from: string; readonly to: string } | undefined {
  const date = activityDateOf(day);
  if (!date) return undefined;
  return { from: `${date.toString()}T00:00:00Z`, to: `${date.add({ days: 1 }).toString()}T00:00:00Z` };
}

/** The finished stage runs of a day, every kind together. */
function runsOf(day: PostSourceDayActivityModel): number {
  return StageOrder.reduce((sum, kind) => sum + (day.runs[kind] ?? 0), 0);
}

/**
 * The new-post terciles over the days that have new posts: the counts at one third and two thirds of them, smallest
 * first. Nothing when no day has a new post.
 */
export function activityTercilesOf(days: readonly PostSourceDayActivityModel[]): ActivityTerciles | undefined {
  const counts = days
    .map((day) => day.newPosts)
    .filter((count) => count > 0)
    .sort((a, b) => a - b);
  if (!counts.length) return undefined;
  const at = (part: number) => counts[Math.max(0, Math.ceil((counts.length * part) / TercileCount) - 1)]!;
  return { first: at(FirstTercile), second: at(SecondTercile) };
}

/** A day's fill step: 0 empty, 1 for runs without new posts, 2-4 by the new-post terciles. */
export function activityLevelOf(
  day: PostSourceDayActivityModel,
  terciles: ActivityTerciles | undefined,
): HeatmapCalendarGridLevel {
  const runs = runsOf(day);
  if (day.newPosts <= 0) return runs > 0 || day.failed > 0 ? 1 : 0;
  if (runs === 0 && day.failed === 0) return 1;
  if (!terciles || day.newPosts <= terciles.first) return LowLevel;
  return day.newPosts <= terciles.second ? MiddleLevel : HighLevel;
}

/** A day's figures, one per card line: each stage's runs, then the failed runs, then the new posts; no zero. */
export function activityFiguresOf(day: PostSourceDayActivityModel): ActivityFigure[] {
  const figures: ActivityFigure[] = [];
  for (const kind of StageOrder) {
    const count = day.runs[kind] ?? 0;
    if (count > 0) figures.push({ key: kind, count: `${count}`, word: WorkLabels[kind].toLowerCase() });
  }
  if (day.failed > 0) figures.push({ key: ActivityFigureKey.Failed, count: `${day.failed}`, word: 'failed' });
  if (day.newPosts > 0) figures.push({ key: ActivityFigureKey.New, count: `+${day.newPosts}`, word: 'new' });
  return figures;
}

/** A figure as one run of words: `3 post preview capture`. @internal */
function activityFigureWords(figure: ActivityFigure): string {
  return `${figure.count} ${figure.word}`;
}

/** A day's tooltip and accessible name: `28 Nov · 3 post preview capture · 5 post followup capture · 10 post content processing · 1 failed · +40 new`. */
export function activityLabelOf(day: PostSourceDayActivityModel): string {
  return [utcDayOf(day.day), ...activityFiguresOf(day).map(activityFigureWords)].join(' · ');
}

/** A day of the summary as a grid cell, with its card's heading and lines. */
export function activityCellOf(
  date: ActivityDate,
  day: PostSourceDayActivityModel,
  terciles: ActivityTerciles | undefined,
): ActivityCell {
  const level = activityLevelOf(day, terciles);
  const label = activityLabelOf(day);
  const heading = utcDayOf(day.day);
  const figures = activityFiguresOf(day);
  if (level === 0) return { date, level, label, heading, figures };
  if (day.failed > 0)
    return {
      date,
      tone: HeatmapCalendarGridTone.Danger,
      level,
      mark: HeatmapCalendarGridMark.Cross,
      label,
      heading,
      figures,
    };
  return { date, tone: HeatmapCalendarGridTone.Success, level, label, heading, figures };
}

/**
 * Every day of the window as a cell, oldest first: a day the summary omits is empty and named by its date alone, so
 * every day reads the same way. A summary day outside the window or with a malformed date is left out.
 */
export function activityCellsOf(days: readonly PostSourceDayActivityModel[], window: ActivityWindow): ActivityCell[] {
  const first = window.from.toString();
  const last = window.to.toString();
  const shown = days.filter((day) => day.day >= first && day.day <= last && activityDateOf(day.day));
  const terciles = activityTercilesOf(shown);
  const byDay = new Map(shown.map((day) => [day.day, day]));
  const cells: ActivityCell[] = [];
  for (let date = window.from; date.toString() <= last; date = date.add({ days: 1 })) {
    const key = date.toString();
    const day = byDay.get(key) ?? { day: key, runs: {}, failed: 0, newPosts: 0 };
    cells.push(activityCellOf(date, day, terciles));
  }
  return cells;
}

/** Counts as the source header prints them, with thousands grouped: `1,901`. */
const Counts = new Intl.NumberFormat('en-GB');

/** A count and its noun, the count grouped: `1,901 new posts`, `1 run`. @internal */
function countWords(count: number, word: string) {
  return `${Counts.format(count)} ${count === 1 ? word : `${word}s`}`;
}

/** How many whole weeks the window spans, rounded: 371 days read `53 weeks`. */
export function activityWeeksOf(window: ActivityWindow): number {
  return Math.round((window.from.until(window.to).days + 1) / DaysPerWeek);
}

/**
 * The window's totals for the panel's heading line, the window first since every count covers it:
 * `53 weeks · 442 runs · 15 failed · 1,901 new posts`. A window without a failed run leaves out the failed count.
 */
export function activityTotalsWords(days: readonly PostSourceDayActivityModel[], window: ActivityWindow): string {
  const first = window.from.toString();
  const last = window.to.toString();
  const totals = days
    .filter((day) => day.day >= first && day.day <= last)
    .reduce(
      (sum, day) => ({
        runs: sum.runs + runsOf(day),
        failed: sum.failed + day.failed,
        newPosts: sum.newPosts + day.newPosts,
      }),
      { runs: 0, failed: 0, newPosts: 0 },
    );
  const parts = [countWords(activityWeeksOf(window), 'week'), countWords(totals.runs, 'run')];
  if (totals.failed > 0) parts.push(`${Counts.format(totals.failed)} failed`);
  parts.push(countWords(totals.newPosts, 'new post'));
  return parts.join(' · ');
}
