import { differenceInMonths } from '@wow-two-beta/fe/foundation/datetime';
import type {
  RunModel,
  SourceAttentionModel,
  SourceHarvestModel,
  SourceHarvestStatus,
  SourceOverviewModel,
  SourceOverviewState,
  SourceStageSummaryModel,
} from '../../contracts';

/**
 * The words the Sources area speaks: source, group, section, harvest, subscriber. Every engine term — pipeline, host
 * lane, tenant, container, scope names — is turned into one of these before it reaches the screen.
 */

/**
 * The tint of a pill or badge. On a card it follows where the pill sits: `glass` and `glassSuccess` on the photo,
 * `frost` on the blurred panel.
 */
export type PillTone =
  'success' | 'warning' | 'danger' | 'info' | 'neutral' | 'dashed' | 'outline' | 'glass' | 'glassSuccess' | 'frost';

/** How a source is read, as its icon shows it. */
export type ReadMethod = 'site' | 'telegram' | 'instagram' | 'social' | 'branch';

/** The view a gallery draws: a grid of cards or a bordered list of rows. */
export type GalleryView = 'cards' | 'rows';

const Locale = 'en-GB';
const time = new Intl.DateTimeFormat(Locale, { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' });
const dayMonth = new Intl.DateTimeFormat(Locale, { day: 'numeric', month: 'short' });
const trendDayMonth = new Intl.DateTimeFormat(Locale, { day: 'numeric', month: 'short', timeZone: 'UTC' });
const trendFullDate = new Intl.DateTimeFormat(Locale, {
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  timeZone: 'UTC',
});
const fullDate = new Intl.DateTimeFormat(Locale, { day: 'numeric', month: 'short', year: 'numeric' });

/** The lowercase labels in a source's reading and harvest controls. */
export const SourceControlLabels = {
  Off: 'off',
  On: 'on',
  RunNow: 'run now',
  LastHarvest: 'last harvest',
  LastSuccessfulHarvest: 'last successful harvest',
  NextScheduledRun: 'next scheduled run',
  NoHarvestYet: 'no harvest yet',
  NotScheduled: 'not scheduled',
  Scheduled: 'scheduled',
  Due: 'due',
  Queued: 'queued',
  Running: 'running',
  ChangeFailed: "couldn't change",
  StartFailed: "couldn't start",
  StopFailed: "couldn't stop",
} as const;

/** One fact of a stacked tooltip, one per line: a `muted` line names the control's action, a `warning` or `danger` one a
 * run that did not succeed. */
export interface TipLine {
  text: string;
  tone?: 'muted' | 'warning' | 'danger';
}

/** Each tooltip line tone's text colour. */
export const TipLineClass: Record<NonNullable<TipLine['tone']>, string> = {
  muted: 'text-muted-foreground',
  warning: 'text-warning',
  danger: 'text-destructive',
};

/** A stacked tooltip as plain text, one fact per line: its `content`, which the `content` slot draws as lines. */
export function tipText(lines: readonly TipLine[]) {
  return lines.map(({ text }) => text).join('\n');
}

/** Parses an instant, or nothing for a missing or unreadable one. @internal */
function instant(value?: string) {
  if (!value) return undefined;
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? undefined : date;
}

/** Whether two instants fall on the same local day. @internal */
function sameDay(a: Date, b: Date) {
  return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
}

/** Counts a noun: `1 source`, `3 sources`. */
export function plural(count: number, word: string, many = `${word}s`) {
  return `${count} ${count === 1 ? word : many}`;
}

/** The venue and city stated in a harvested post. */
export function sourcePostPlace(venue?: string, city?: string) {
  return [...new Set([venue?.trim(), city?.trim()].filter(Boolean))].join(' · ');
}

/** A time of day for today (`13:12`), else the day and time (`9 Nov 13:12`). */
export function clockOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return '—';
  return sameDay(date, now) ? time.format(date) : `${dayMonth.format(date)} ${time.format(date)}`;
}

/** When something happened, in words: `today 13:12`, `yesterday 05:20`, `9 Nov 13:12`. */
export function whenOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return '—';
  if (sameDay(date, now)) return `today ${time.format(date)}`;
  const yesterday = new Date(now);
  yesterday.setDate(now.getDate() - 1);
  if (sameDay(date, yesterday)) return `yesterday ${time.format(date)}`;
  return `${(date.getFullYear() === now.getFullYear() ? dayMonth : fullDate).format(date)} ${time.format(date)}`;
}

/** The instant a stated end covers: a day-only value (`2026-11-21`) runs to that day's end. @internal */
function endInstant(value?: string) {
  const date = instant(value);
  if (!date || !value) return undefined;
  return /^\d{4}-\d{2}-\d{2}$/.test(value) ? new Date(date.getTime() + 86_400_000) : date;
}

/**
 * Whether an event the post states is still on: `ongoing` from its start to its end, `finished` after its end. With
 * no stated end it says nothing, since a start alone cannot tell a one-evening show from a month-long exhibition.
 */
export function timingOf(startsAt?: string, endsAt?: string, now = new Date()): 'ongoing' | 'finished' | undefined {
  const end = endInstant(endsAt);
  if (!end) return undefined;
  if (end.getTime() <= now.getTime()) return 'finished';
  const start = instant(startsAt);
  return start && start.getTime() <= now.getTime() ? 'ongoing' : undefined;
}

/**
 * Formats elapsed time for an icon-led label. Counts completed units from minutes through calendar months and years.
 */
export function ageOf(value?: string, now = new Date(), compact = false) {
  const date = instant(value);
  if (!date) return '—';
  const minutes = Math.floor((now.getTime() - date.getTime()) / 60_000);
  if (minutes < 1) return 'just now';
  if (minutes < 60) return `${minutes} min`;
  const hours = Math.floor(minutes / 60);
  if (hours < 24) return compact ? `${hours} h` : plural(hours, 'hour');
  const months = differenceInMonths(date, now);
  if (months >= 12) return plural(Math.floor(months / 12), 'year');
  if (months > 0) return plural(months, 'month');
  return plural(Math.floor(hours / 24), 'day');
}

/** The same count with `ago`: `5 min ago`, `3 hours ago`, `1 year ago`; `just now` stays as it is. */
export function agoOf(value?: string, now = new Date()) {
  const age = ageOf(value, now);
  return age === 'just now' || age === '—' ? age : `${age} ago`;
}

/** When SCFD last updated its stored copy of a post, only when that came more than a minute after it first took it. */
export function updatedAtOf(firstSeenAt?: string, lastChangedAt?: string) {
  const first = instant(firstSeenAt);
  const last = instant(lastChangedAt);
  return first && last && last.getTime() - first.getTime() > 60_000 ? lastChangedAt : undefined;
}

/** A harvest's next scheduled time, rounded up to the next minute, hour or day. */
export function nextHarvestWords(value?: string, now = new Date(), compact = false) {
  const due = instant(value);
  if (!due) return compact ? SourceControlLabels.NotScheduled : 'No harvest scheduled';
  const remaining = due.getTime() - now.getTime();
  if (remaining <= 0) return compact ? SourceControlLabels.Due : 'Next harvest due';
  const minutes = Math.ceil(remaining / 60_000);
  const prefix = compact ? '' : 'Next harvest in ';
  if (minutes < 60) return `${prefix}${minutes} min`;
  if (minutes < 1440) {
    const hours = compact ? `${Math.floor(minutes / 60)} h` : plural(Math.floor(minutes / 60), 'hour');
    return `${prefix}${hours}${minutes % 60 ? ` ${minutes % 60} min` : ''}`;
  }
  return `${prefix}${plural(Math.floor(minutes / 1440), 'day')}`;
}

const monthShort = new Intl.DateTimeFormat(Locale, { month: 'short', timeZone: 'UTC' });

/** The year, month and day a stated value names, read from its own text so the viewer's time zone never moves it. */
function calendarPartsOf(value?: string) {
  const match = /^(\d{4})-(\d{2})(?:-(\d{2}))?/.exec(value ?? '');
  if (!match) return undefined;
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = match[3] ? Number(match[3]) : undefined;
  if (month < 1 || month > 12 || (day !== undefined && (day < 1 || day > 31))) return undefined;
  return { year, month, ...(day === undefined ? {} : { day }) };
}
type CalendarParts = NonNullable<ReturnType<typeof calendarPartsOf>>;
const dayKey = (parts: CalendarParts) => (parts.year * 12 + parts.month) * 32 + (parts.day ?? 0);
const monthName = (parts: CalendarParts) => monthShort.format(new Date(Date.UTC(parts.year, parts.month - 1, 1)));

/**
 * An event's dates as the card writes them: one day `21 Nov`, a range in one month `21–23 Nov`, across months
 * `28 Nov – 2 Dec`. A year appears only when it is not the current one, once, at the end. A range over New Year of
 * under twelve months writes no start year, since the order of the months gives it: `30 Dec – 1 Jan 2027`, or
 * `30 Dec – 1 Jan` when the end is this year. Only a range longer than a year writes both years. A month-only start
 * reads `Nov`; an end before the start, or with no day, is ignored; text that names no date gives nothing. The days
 * are read from the stated text, never shifted into the viewer's time zone.
 */
export function eventDatesOf(startsAt?: string, endsAt?: string, now = new Date()) {
  const start = calendarPartsOf(startsAt);
  if (!start) return undefined;
  const thisYear = now.getFullYear();
  const withYear = (text: string, year: number) => (year === thisYear ? text : `${text} ${year}`);
  const dayText = (parts: CalendarParts) =>
    parts.day === undefined ? monthName(parts) : `${parts.day} ${monthName(parts)}`;
  const end = calendarPartsOf(endsAt);
  if (start.day === undefined || !end || end.day === undefined || dayKey(end) <= dayKey(start))
    return withYear(dayText(start), start.year);
  if (end.year === start.year && end.month === start.month)
    return withYear(`${start.day}–${end.day} ${monthName(start)}`, start.year);
  if (end.year === start.year) return withYear(`${dayText(start)} – ${dayText(end)}`, start.year);
  const overYear = dayKey({ ...end, year: start.year }) < dayKey(start);
  if (overYear && end.year === start.year + 1) return withYear(`${dayText(start)} – ${dayText(end)}`, end.year);
  return `${dayText(start)} ${start.year} – ${dayText(end)} ${end.year}`;
}

/** A public web address to link out to — `http` or `https`, with no credentials — or nothing. */
export function webUrlOf(value?: string) {
  if (!value) return undefined;
  try {
    const url = new URL(value);
    return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password ? url.href : undefined;
  } catch {
    return undefined;
  }
}

/** A calendar date: `21 Nov 2026`. */
export function dateOf(value?: string) {
  const date = instant(value);
  return date ? fullDate.format(date) : '—';
}

/** A date with its time: `21 Nov 2026, 17:00`; a date-only value keeps the date alone. */
export function dateTimeOf(value?: string) {
  const date = instant(value);
  if (!date) return '—';
  return /T\d{2}:\d{2}/.test(value ?? '') ? `${fullDate.format(date)}, ${time.format(date)}` : fullDate.format(date);
}

/** The date a day of a 14-day trend stands for, oldest first, the last one today. */
export function trendDayOf(index: number, length: number, now = new Date()) {
  const date = new Date(now);
  date.setUTCDate(now.getUTCDate() - (length - 1 - index));
  return date;
}

/** The first date of a 14-day trend: `28 Oct`. */
export function trendStartOf(length: number, now = new Date()) {
  return trendDayMonth.format(trendDayOf(0, length, now));
}

/** A UTC calendar day (`2026-11-28`) as the trend reads it, `28 Nov`, or with its year, `28 Nov 2026`. */
export function utcDayOf(day: string, withYear = false) {
  const date = instant(`${day}T00:00:00Z`);
  if (!date) return day;
  return (withYear ? trendFullDate : trendDayMonth).format(date);
}

/** Reads an ISO-8601 duration (`PT6H`, `P1D`, `PT90M`) as minutes; nothing for an unreadable one. */
export function minutesOf(duration?: string) {
  const match = duration?.match(
    /^P(?:(\d+(?:\.\d+)?)W)?(?:(\d+(?:\.\d+)?)D)?(?:T(?:(\d+(?:\.\d+)?)H)?(?:(\d+(?:\.\d+)?)M)?(?:(\d+(?:\.\d+)?)S)?)?$/,
  );
  if (!match || duration === 'P' || duration === 'PT') return undefined;
  return (
    Number(match[1] ?? 0) * 10080 +
    Number(match[2] ?? 0) * 1440 +
    Number(match[3] ?? 0) * 60 +
    Number(match[4] ?? 0) +
    Number(match[5] ?? 0) / 60
  );
}

/** An interval in words: `every 6 hours`, `every hour`, `daily`, `weekly`, `every 30 minutes`. */
export function intervalWords(duration?: string) {
  const minutes = minutesOf(duration);
  if (minutes === undefined) return 'on demand';
  if (minutes === 10080) return 'weekly';
  if (minutes === 1440) return 'daily';
  if (minutes % 1440 === 0) return `every ${minutes / 1440} days`;
  if (minutes === 60) return 'every hour';
  if (minutes % 60 === 0) return `every ${minutes / 60} hours`;
  return `every ${Math.round(minutes)} minutes`;
}

/** How often a section is harvested: `every 6 hours`, or `on demand` without a schedule. */
export function harvestWords(captureEvery?: string) {
  return captureEvery ? intervalWords(captureEvery) : 'on demand';
}

/** How often a section is checked for changes: `checks daily`; nothing when it is not checked. */
export function checkWords(checkEvery?: string) {
  return checkEvery ? `checks ${intervalWords(checkEvery)}` : undefined;
}

/** The check choice a schedule matches: off, daily or weekly. */
export function checkChoiceOf(checkEvery?: string): 'off' | 'daily' | 'weekly' {
  const minutes = minutesOf(checkEvery);
  if (minutes === undefined) return 'off';
  return minutes >= 10080 ? 'weekly' : 'daily';
}

/** The hours a capture schedule runs every, rounded to a whole hour. */
export function hoursOf(captureEvery?: string) {
  const minutes = minutesOf(captureEvery);
  return minutes === undefined ? undefined : Math.max(1, Math.round(minutes / 60));
}

/** How politely a source is read: `a page every 5 s`. */
export function paceWords(minDelayMs: number) {
  const seconds = Math.round(minDelayMs / 100) / 10;
  return `a page every ${seconds} s`;
}

/** Turns an engine code (`page_limit`, `rateLimited`) into plain words. @internal */
function codeWords(code: string) {
  return code
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/[_-]+/g, ' ')
    .trim()
    .toLowerCase();
}

/** Why a run stopped, in words: `5-page limit`. */
export function reasonWords(reason?: string, maxPages?: number) {
  if (!reason) return undefined;
  if (reason === 'page_limit') return maxPages ? `${maxPages}-page limit` : 'page limit';
  if (reason === 'exhausted' || reason === 'completed') return undefined;
  return codeWords(reason);
}

/** A source's state, as its pill reads. */
export const StateWords: Record<SourceOverviewState, string> = {
  harvesting: 'harvesting',
  healthy: 'healthy',
  needsAttention: 'needs attention',
  idle: 'idle',
};

/** A run status in words. */
export function statusWords(status: SourceHarvestStatus | RunModel['status']) {
  return status === 'running' ? 'running' : codeWords(status);
}

/**
 * What the last harvest found, as one pill reads: `3 hours ago · +4 new · 23 found`. The pill's icon says `last
 * harvest`, `found` counts the links the harvest listed and `new` those never seen before. The last label names
 * outcomes such as `partial` or `failed`.
 */
export function lastHarvestText(harvest?: SourceHarvestModel, now = new Date()) {
  if (!harvest) return SourceControlLabels.NoHarvestYet;
  if (harvest.status === 'running') return 'harvesting now';
  if (harvest.status === 'queued') return 'harvest queued';
  const found = `${agoOf(harvest.at, now)} · ${harvest.newPosts ? `+${harvest.newPosts}` : '0'} new · ${harvest.found} found`;
  return harvest.status === 'completed' ? found : `${found} · ${statusWords(harvest.status)}`;
}

/**
 * How the last harvest ended, when it stopped short: `partial · page limit`; nothing for a clean one. A reason that
 * says the same as the status (`cancelled · cancelled`) is dropped.
 */
export function lastHarvestNote(harvest?: SourceHarvestModel) {
  if (!harvest || harvest.status === 'completed' || harvest.status === 'running' || harvest.status === 'queued')
    return '';
  const status = statusWords(harvest.status);
  const reason = harvest.reason ? codeWords(harvest.reason) : '';
  return [status, reason.toLowerCase() === status.toLowerCase() ? '' : reason].filter(Boolean).join(' · ');
}

/** The last-harvest pill uses a dashed border when nothing was harvested yet. */
export function lastHarvestTone(harvest?: SourceHarvestModel): PillTone {
  return harvest ? 'outline' : 'dashed';
}

/** The line under a source's name: `last harvest 13:12 · next 19:12`, or `never harvested`. */
export function harvestTimesText(source: Pick<SourceOverviewModel, 'lastHarvest' | 'nextHarvestAt'>, now = new Date()) {
  const parts = [
    ...(source.lastHarvest ? [`last harvest ${clockOf(source.lastHarvest.at, now)}`] : ['never harvested']),
    ...(source.nextHarvestAt ? [`next ${clockOf(source.nextHarvestAt, now)}`] : []),
  ];
  return parts.join(' · ');
}

/** How a source family is read, as its icon shows it. */
export function readMethodOf(family: string): ReadMethod {
  if (family === 'telegram') return 'telegram';
  if (family === 'instagram') return 'instagram';
  if (family === 'branch') return 'branch';
  if (['whatsapp', 'facebook', 'youtube', 'threads', 'x'].includes(family)) return 'social';
  return 'site';
}

/** The read method in words, for an icon's title. */
export const ReadMethodWords: Record<ReadMethod, string> = {
  site: 'read from its website',
  telegram: 'read from Telegram',
  instagram: 'read from Instagram',
  social: 'read from a social network',
  branch: 'a branch',
};

/** A post kind's chip label: `event` gives `Events`. */
export function kindPlural(kind: string) {
  const word = codeWords(kind || 'post');
  const many = word.endsWith('s') ? word : `${word}s`;
  return many.charAt(0).toUpperCase() + many.slice(1);
}

/** A run's kind in words. */
export function runKindWords(kind: RunModel['kind']) {
  if (kind === 'capture') return 'harvest';
  if (kind === 'check') return 'check';
  if (kind === 'refresh') return 'refresh';
  if (kind === 'discover') return 'find links';
  return codeWords(kind);
}

/** The label a failure's kind reads as, beside its own sentence. @internal */
const OutcomeWords: Readonly<Record<string, string>> = {
  timeout: 'timed out',
  challenge: 'bot check',
  captcha: 'captcha',
  refused: 'refused',
  blocked: 'blocked',
  rateLimited: 'rate limited',
  rate_limited: 'rate limited',
  notFound: 'not found',
  not_found: 'not found',
  httpError: 'site error',
  http_error: 'site error',
};

/** A failure's kind as a short label: `timeout` gives `timed out`. */
export function outcomeWords(outcome: string) {
  return OutcomeWords[outcome] ?? codeWords(outcome);
}

/** Makes one sentence of a message: a capital first letter and a closing stop. @internal */
function sentence(text: string) {
  const trimmed = text.trim();
  if (!trimmed) return '';
  const capital = trimmed.charAt(0).toUpperCase() + trimmed.slice(1);
  return /[.!?…]$/.test(capital) ? capital : `${capital}.`;
}

/** A run's problem split in two: the failure's kind as a small label, and its message as its own sentence. */
export function runProblem(run: Pick<RunModel, 'fetchOutcome' | 'message' | 'status'>) {
  if (!run.fetchOutcome && !run.message) return undefined;
  return {
    label: run.fetchOutcome ? outcomeWords(run.fetchOutcome) : statusWords(run.status),
    sentence: run.message ? sentence(run.message) : '',
  };
}

/** What a run found, in words: `4 new of 23 found · stopped at the 5-page limit`. */
export function runFoundWords(run: RunModel, maxPages?: number) {
  if (run.status === 'queued') return 'waiting to start';
  if (run.status === 'running') return 'reading the source';
  const stop =
    run.completionReason === 'page_limit'
      ? `stopped at the ${reasonWords(run.completionReason, maxPages)}`
      : reasonWords(run.completionReason);
  if (run.status === 'failed' && !run.captured && !run.discovered) return 'nothing harvested';
  if (run.kind === 'capture') {
    const added = run.newPosts ?? run.captured;
    const updated = run.newPosts === undefined ? 0 : Math.max(0, run.captured - added);
    const found = run.discovered ? `${added} new of ${run.discovered} found` : `${added} new`;
    return [found, updated ? `${updated} updated` : '', stop].filter(Boolean).join(' · ');
  }
  const changed = run.captured ? `${plural(run.captured, 'post')} changed` : 'nothing changed';
  return [changed, run.unchanged ? `${run.unchanged} unchanged` : '', stop].filter(Boolean).join(' · ');
}

/** The part of a post a changed field names. @internal */
const FieldWords: Readonly<Record<string, string>> = {
  title: 'the title',
  text: 'the text',
  kind: 'the kind',
  author: 'the author',
  prices: 'the offers',
  postedAt: 'the posted date',
  dates: 'the dates',
  location: 'the place',
  contacts: 'the contacts',
  media: 'the images',
  links: 'the links',
  sourceTags: 'the tags',
  tags: 'the tags',
  language: 'the language',
  extras: 'other details',
};

/** What a revision changed, in words: `created` reads `first harvest`, fields `the place and the dates changed`. */
export function changedWords(changed: readonly string[]) {
  if (!changed.length) return 'no recorded change';
  if (changed.includes('created')) return 'first harvest';
  const parts = [...new Set(changed.map((field) => FieldWords[field] ?? codeWords(field)))];
  const list = parts.length > 1 ? `${parts.slice(0, -1).join(', ')} and ${parts.at(-1)}` : parts[0]!;
  return `${list} changed`;
}

/** Where a source can be opened in a browser: its site, its Telegram channel or its Instagram page. */
export function siteUrlOf(family: string, handle: string) {
  if (/^https?:\/\//i.test(handle)) return handle;
  const name = handle.replace(/^@/, '');
  if (family === 'telegram') return `https://t.me/${name}`;
  if (family === 'instagram') {
    if (/^(www\.)?instagram\.com\/?$/i.test(name)) return `https://${name.replace(/\/$/, '')}/`;
    return `https://www.instagram.com/${name.replace(/\/$/, '')}/`;
  }
  return /^[\w.-]+\.[a-z]{2,}(\/.*)?$/i.test(handle) ? `https://${handle}` : undefined;
}

/** A URL without its scheme, for a menu row: `www.afisha.uz/ru/fashion`. */
export function shortUrl(url: string) {
  return url.replace(/^https?:\/\//i, '').replace(/\/$/, '');
}

/**
 * An image address the console may draw: a public web address, or an inline raster or SVG image. Anything else —
 * another scheme, embedded credentials, an unreadable value — gives nothing, so no image block shows.
 */
export function imageSrcOf(value?: string) {
  if (!value) return undefined;
  if (/^\/api\/sources\/[a-f0-9-]{36}\/assets\/[a-f0-9-]{36}$/i.test(value)) return value;
  if (/^data:image\/(png|jpeg|gif|webp|avif|svg\+xml)[;,]/i.test(value)) return value;
  try {
    const url = new URL(value);
    return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password ? url.href : undefined;
  } catch {
    return undefined;
  }
}

/** The Overview's lines that stand alone: the healthy attention line, the worker row and the load states. */
export const OverviewWords = {
  NothingNeedsYou: 'Nothing needs you · no failures, pauses or refusals in 7 days',
  WorkerOff: 'The harvest worker is off on this server · queued runs wait',
  Checking: 'Checking what needs you…',
  SummaryFailed: 'Could not check what needs you.',
  SummaryUnavailable: 'This server does not report what needs you.',
  Retry: 'Retry',
  LoadingSections: 'Loading sections…',
  SectionsFailed: 'Could not load the sections.',
  NoSections: 'No section has a stage to run',
  NotRunYet: 'Not run yet',
  OpenInPipelines: 'Open in Pipelines',
  ShowFewer: 'Show fewer',
  Activity: 'Activity',
  LoadingActivity: 'Loading activity…',
  ActivityFailed: 'Could not load the activity.',
  FewerNewPosts: 'Fewer new posts',
  MoreNewPosts: 'More',
  FailedRun: 'A run failed',
} as const;

/** The name a severity glyph reads to a screen reader. */
export const SeverityWords = { danger: 'Problem', warning: 'Warning' } as const;

/** The link an attention row ends with: the tab that owns the problem. */
export const AttentionTabWords = { pipelines: 'Pipelines', activity: 'Activity', settings: 'Settings' } as const;

/** The fold under the Pipelines panel's first rows: `2 more`. */
export function moreSectionsWords(count: number) {
  return `${count} more`;
}

/** A span in compact units: `5 min`, `2 h 10 min`, `3 d`; whole days drop their hours. @internal */
function spanWords(minutes: number, withMinutes = true) {
  if (minutes < 60) return `${minutes} min`;
  if (minutes < 1440) {
    const rest = minutes % 60;
    return `${Math.floor(minutes / 60)} h${withMinutes && rest ? ` ${rest} min` : ''}`;
  }
  return `${Math.floor(minutes / 1440)} d`;
}

/** How long ago something was, compact: `just now`, `5 min`, `3 h`, `2 d`. */
export function shortAgeOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return '—';
  const minutes = Math.floor((now.getTime() - date.getTime()) / 60_000);
  return minutes < 1 ? 'just now' : spanWords(minutes, false);
}

/** How long until something is due, rounded up to the next minute: `in 5 min`, `in 2 h 10 min`, `in 3 d`. */
export function dueInWords(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return undefined;
  return `in ${spanWords(Math.max(1, Math.ceil((date.getTime() - now.getTime()) / 60_000)))}`;
}

/** A schedule's interval, compact: `PT5M` reads `5 min`, `PT90M` `1 h 30 min`, `P1D` `1 d`; nothing for none. */
export function cadenceWords(every?: string) {
  const minutes = minutesOf(every);
  if (!minutes) return undefined;
  if (minutes < 1) return `${Math.round(minutes * 60)} s`;
  const whole = Math.round(minutes);
  const days = Math.floor(whole / 1440);
  const hours = Math.floor((whole % 1440) / 60);
  const rest = whole % 60;
  return [days ? `${days} d` : '', hours ? `${hours} h` : '', rest ? `${rest} min` : ''].filter(Boolean).join(' ');
}

/** A stage's next run as its cell reads it, and the tone it takes. */
export interface StageNextWords {
  readonly text: string;
  readonly tone: 'default' | 'muted' | 'warning';
}

/**
 * When a stage runs next: `in 2 h 10 min`; `overdue 3 d` in the warning tone; `due now` once its time has come;
 * `on demand`, muted, without a schedule. A past time is never shown as a bare clock.
 */
export function stageNextWords(
  stage: Pick<SourceStageSummaryModel, 'mode' | 'nextDueAt' | 'overdue'>,
  now = new Date(),
): StageNextWords {
  if (stage.mode !== 'scheduled') return { text: 'on demand', tone: 'muted' };
  const due = instant(stage.nextDueAt);
  if (stage.overdue) {
    const late = due ? Math.max(1, Math.floor((now.getTime() - due.getTime()) / 60_000)) : 0;
    return { text: late ? `overdue ${spanWords(late, false)}` : 'overdue', tone: 'warning' };
  }
  if (!due) return { text: SourceControlLabels.Scheduled, tone: 'muted' };
  if (due.getTime() <= now.getTime()) return { text: 'due now', tone: 'default' };
  return { text: dueInWords(stage.nextDueAt, now)!, tone: 'default' };
}

/**
 * Why a run stopped, only when that says more than its status: a `cancelled` run's `cancelled` reason is dropped, and
 * a `partial` run's `page_limit` reads `page limit`.
 */
export function distinctReasonWords(status: SourceHarvestStatus | RunModel['status'], reason?: string) {
  const words = reasonWords(reason);
  return words && words.toLowerCase() !== statusWords(status).toLowerCase() ? words : undefined;
}

/** What a stage's run found, in its own terms: links found, new posts of those found, or posts processed. @internal */
function stageFoundWords(kind: SourceStageSummaryModel['kind'] | undefined, run: SourceHarvestModel) {
  if (kind === 'discover') return `${run.found} found`;
  if (kind === 'process') return `${run.newPosts} processed`;
  return `${run.newPosts} new · ${run.found} found`;
}

/**
 * A stage cell's stacked tooltip, one fact per line: the stage, the full date of its active or last run, how that
 * ended and what it found, the harvest backlog, then the action hint in muted text.
 */
export function stageTipLines(label: string, stage: SourceStageSummaryModel | undefined, hint?: string): TipLine[] {
  const run = stage?.activeRun ?? stage?.lastRun;
  const lines: TipLine[] = [{ text: label }];
  if (!run) lines.push({ text: OverviewWords.NotRunYet });
  else {
    const reason = distinctReasonWords(run.status, run.reason);
    const status = statusWords(run.status);
    lines.push({ text: dateTimeOf(run.at) });
    lines.push({
      text: [status.charAt(0).toUpperCase() + status.slice(1), reason].filter(Boolean).join(' · '),
      ...(run.status === 'failed'
        ? { tone: 'danger' as const }
        : ['cancelled', 'interrupted'].includes(run.status)
          ? { tone: 'warning' as const }
          : {}),
    });
    if (!stage?.activeRun && (run.status === 'completed' || run.status === 'partial' || run.newPosts || run.found))
      lines.push({ text: stageFoundWords(stage?.kind, run) });
  }
  if (stage?.pending) lines.push({ text: `${stage.pending} waiting for a harvest` });
  if (hint) lines.push({ text: hint, tone: 'muted' });
  return lines;
}

/** What a section's followers read: `2 subscribers`. */
export function followerWords(count: number) {
  return plural(count, 'subscriber');
}

/** The Pipelines panel's line for a source whose every stage waits for an operator. */
export function onDemandWords(sections: number) {
  return `No automatic runs · ${plural(sections, 'section')} on demand`;
}

/** How a stage's last run ended, as the attention row says it. @internal */
const StoppedWords: Readonly<Record<string, string>> = {
  failed: 'failed',
  cancelled: 'was cancelled',
  interrupted: 'was interrupted',
  partial: 'stopped short',
};

/** What an attention row's fact names: its section, its stage, that stage's last status and its backlog. */
export interface AttentionNames {
  readonly section?: string;
  readonly stage?: string;
  readonly status?: SourceHarvestStatus | RunModel['status'];
  readonly pending?: number;
}

/**
 * One problem in one line: `Discover failed in Concerts · rate limited`, `3 failures in a row`, `The host is paused ·
 * rate limited`. A reason that says the same as the status is dropped.
 */
export function attentionFact(row: SourceAttentionModel, names: AttentionNames = {}) {
  const where = names.section ? ` in ${names.section}` : '';
  const stage = names.stage ?? 'A stage';
  const why = (reason?: string) => (reason ? ` · ${reason}` : '');
  const count = row.count ?? 1;
  switch (row.kind) {
    case 'stageFailed': {
      const status = names.status ?? (row.severity === 'danger' ? 'failed' : undefined);
      const verb = (status && StoppedWords[status]) ?? 'stopped';
      return `${stage} ${verb}${where}${why(status ? distinctReasonWords(status, row.reason) : reasonWords(row.reason))}`;
    }
    case 'stageOverdue':
      return `${stage} is overdue${where}`;
    case 'backlog':
      return `${names.stage ?? 'Harvest'} backlog${where} · ${row.count ?? names.pending ?? 0} waiting`;
    case 'consecutiveFailures':
      return `${plural(count, 'failure')} in a row`;
    case 'hostPaused':
      return `The host is paused${why(row.reason && outcomeWords(row.reason))}`;
    case 'refusal':
      return `The host refused a read${why(row.reason && outcomeWords(row.reason))}`;
    case 'runsNeedAttention':
      return `${plural(count, 'run')} ${count === 1 ? 'needs' : 'need'} attention`;
    default:
      return codeWords(String(row.kind));
  }
}

/** An attention row's age: `3 h` ago, or `for 1 h 40 min` while a pause lasts; nothing without a time. */
export function attentionAgeOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return undefined;
  return date.getTime() > now.getTime() ? `for ${dueInWords(value, now)!.slice(3)}` : shortAgeOf(value, now);
}
