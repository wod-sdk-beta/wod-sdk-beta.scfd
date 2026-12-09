import { InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { differenceInMonths } from '@wow-two-beta/fe/foundation/datetime';
import {
  type RunModel,
  type PostSourceAttentionModel,
  type PostSourcePostFollowUpCaptureModel,
  type PostSourcePostFollowUpCaptureStatus,
  PostSourceOverviewState,
  RunStatus,
  PostSourceReadMethod,
  PostSourceType,
  AttentionKind,
  FetchOutcomeType,
  RunReasonType,
} from '../../contracts';

import {
  HoursPerDay,
  MaxDayOfMonth,
  MillisecondsPerDay,
  MillisecondsPerMinute,
  MillisecondsPerSecond,
  MinutesPerDay,
  MinutesPerHour,
  MinutesPerWeek,
  MonthsPerYear,
  SecondsPerMinute,
} from './TimeUnits';

import { CheckChoice } from './CheckChoice';

/** Defines the tone of a tooltip line. */
export const TipTone = {
  /** Refers to the muted tone. */
  Muted: 'muted',
  /** Refers to the warning tone. */
  Warning: 'warning',
  /** Refers to the danger tone. */
  Danger: 'danger',
} as const;

export type TipTone = (typeof TipTone)[keyof typeof TipTone];

/** The no-value placeholder a word reads as when a date or span is missing. @internal */
const NoValue = '—';

/** How a source shows a run that has just happened. @internal */
const JustNow = 'just now';

/** A day-only value: `2026-11-21`. @internal */
const DateOnlyRegex = /^\d{4}-\d{2}-\d{2}$/;

/** The year, month and optional day a stated value starts with. @internal */
const CalendarDateRegex = /^(\d{4})-(\d{2})(?:-(\d{2}))?/;

/** A value that carries a time of day: `T09:30`. @internal */
const TimeOfDayRegex = /T\d{2}:\d{2}/;

/** An ISO-8601 duration with week, day, hour, minute and second parts. @internal */
const IsoDurationRegex =
  /^P(?:(\d+(?:\.\d+)?)W)?(?:(\d+(?:\.\d+)?)D)?(?:T(?:(\d+(?:\.\d+)?)H)?(?:(\d+(?:\.\d+)?)M)?(?:(\d+(?:\.\d+)?)S)?)?$/;

/** The ISO-8601 durations that name no time at all. @internal */
const EmptyDurations: readonly string[] = ['P', 'PT'];

/** The boundary between a lower-case and an upper-case letter: `rateLimited`. @internal */
const CamelCaseBoundary = /([a-z])([A-Z])/g;

/** The underscores and dashes an engine code joins words with. @internal */
const WordSeparators = /[_-]+/g;

/** The punctuation that ends a sentence. @internal */
const SentenceEnd = /[.!?…]$/;

/** The scheme and a leading `www.` of an address. @internal */
const AddressPrefix = /^[a-z][a-z\d+.-]*:\/\/(www\.)?/i;

/** An asset's own route under its source. @internal */
const PostSourceAssetPath = /^\/api\/post-sources\/[a-f0-9-]{36}\/assets\/[a-f0-9-]{36}$/i;

/** An inline image: `data:image/png;base64,…`. @internal */
const ImageDataUrl = /^data:image\/(png|jpeg|gif|webp|avif|svg\+xml)[;,]/i;

/** A trailing slash. @internal */
const TrailingSlash = /\/$/;

/** The pace is rounded to a tenth of a second: this many milliseconds (ms). @internal */
const PaceStepMs = 100;

/** Tenths of a second in one second. @internal */
const PaceStepsPerSecond = 10;

/** The source types the icon draws as a social network (icon `social`). @internal */
const SocialTypes: readonly string[] = [
  PostSourceType.WhatsApp,
  PostSourceType.Facebook,
  PostSourceType.YouTube,
  PostSourceType.Threads,
  PostSourceType.TikTok,
  PostSourceType.X,
];

/**
 * The words the Sources area speaks: source, publisher, section, collection, subscriber. Every engine term — pipeline, host
 * lane, tenant, scope names — is turned into one of these before it reaches the screen.
 */

/** Defines how a source is read, as its icon shows it. */
export const ReadMethod = {
  /** Refers to the site method. */
  Site: 'site',
  /** Refers to the telegram method. */
  Telegram: 'telegram',
  /** Refers to the instagram method. */
  Instagram: 'instagram',
  /** Refers to the social method. */
  Social: 'social',
  /** Refers to the branch method. */
  Branch: 'branch',
} as const;

export type ReadMethod = (typeof ReadMethod)[keyof typeof ReadMethod];

/** Defines the view a gallery draws: a grid of cards or a bordered list of rows. */
export const GalleryView = {
  /** Refers to the cards view. */
  Cards: 'cards',
  /** Refers to the rows view. */
  Rows: 'rows',
} as const;

export type GalleryView = (typeof GalleryView)[keyof typeof GalleryView];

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

/** The lowercase labels in a source's reading and collection controls. */
export const PostSourceControlLabels = {
  Off: 'off',
  On: 'on',
  RunNow: 'run now',
  LastCollection: 'last collection',
  LastSuccessfulCollection: 'last successful collection',
  NextScheduledRun: 'next scheduled run',
  NoCollectionYet: 'no collection yet',
  NotScheduled: 'not scheduled',
  Scheduled: 'scheduled',
  Due: 'due',
  Queued: 'queued',
  Running: 'running',
  UpdateFailed: "couldn't change",
  StartFailed: "couldn't start",
  StopFailed: "couldn't stop",
} as const;

/** One fact of a stacked tooltip, one per line: a `muted` line names the control's action, a `warning` or `danger` one a
 * run that did not succeed. */
export interface TipLine {
  text: string;
  tone?: TipTone;
}

/** Each tooltip line tone's text colour. */
export const TipLineClass: Record<NonNullable<TipLine['tone']>, string> = {
  [TipTone.Muted]: 'text-muted-foreground',
  [TipTone.Warning]: 'text-warning',
  [TipTone.Danger]: 'text-destructive',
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

/** The venue and city stated in a collected post. */
export function postSourcePostPlace(venue?: string, city?: string) {
  return [...new Set([venue?.trim(), city?.trim()].filter(Boolean))].join(' · ');
}

/** A time of day for today (`13:12`), else the day and time (`9 Nov 13:12`). */
export function clockOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return NoValue;
  return sameDay(date, now) ? time.format(date) : `${dayMonth.format(date)} ${time.format(date)}`;
}

/** When something happened, in words: `today 13:12`, `yesterday 05:20`, `9 Nov 13:12`. */
export function whenOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return NoValue;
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
  return DateOnlyRegex.test(value) ? new Date(date.getTime() + MillisecondsPerDay) : date;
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
  if (!date) return NoValue;
  const minutes = Math.floor((now.getTime() - date.getTime()) / MillisecondsPerMinute);
  if (minutes < 1) return JustNow;
  if (minutes < MinutesPerHour) return `${minutes} min`;
  const hours = Math.floor(minutes / MinutesPerHour);
  if (hours < HoursPerDay) return compact ? `${hours} h` : plural(hours, 'hour');
  const months = differenceInMonths(date, now);
  if (months >= MonthsPerYear) return plural(Math.floor(months / MonthsPerYear), 'year');
  if (months > 0) return plural(months, 'month');
  return plural(Math.floor(hours / HoursPerDay), 'day');
}

/** The same count with `ago`: `5 min ago`, `3 hours ago`, `1 year ago`; `just now` stays as it is. */
export function agoOf(value?: string, now = new Date()) {
  const age = ageOf(value, now);
  return age === JustNow || age === NoValue ? age : `${age} ago`;
}

/** When SCFD last updated its stored copy of a post, only when that came more than a minute after it first took it. */
export function updatedAtOf(firstSeenAt?: string, lastUpdatedAt?: string) {
  const first = instant(firstSeenAt);
  const last = instant(lastUpdatedAt);
  return first && last && last.getTime() - first.getTime() > 60_000 ? lastUpdatedAt : undefined;
}

/**
 * A collection's next scheduled time, rounded up to the next minute, hour or day. Once it has passed, the compact words
 * read `due`, and `due · 4 min late` from a minute late on.
 */
export function nextPostFollowUpCaptureWords(value?: string, now = new Date(), compact = false) {
  const due = instant(value);
  if (!due) return compact ? PostSourceControlLabels.NotScheduled : 'No collection scheduled';
  const remaining = due.getTime() - now.getTime();
  if (remaining <= 0) {
    if (!compact) return 'Next collection due';
    // Late by a minute or more: `due · 4 min late`, in the attention rows' age words.
    return -remaining < 60_000
      ? PostSourceControlLabels.Due
      : `${PostSourceControlLabels.Due} · ${attentionAgeOf(value, now)} late`;
  }
  const minutes = Math.ceil(remaining / MillisecondsPerMinute);
  const prefix = compact ? '' : 'Next collection in ';
  if (minutes < MinutesPerHour) return `${prefix}${minutes} min`;
  if (minutes < MinutesPerDay) {
    const hours = compact
      ? `${Math.floor(minutes / MinutesPerHour)} h`
      : plural(Math.floor(minutes / MinutesPerHour), 'hour');
    return `${prefix}${hours}${minutes % MinutesPerHour ? ` ${minutes % MinutesPerHour} min` : ''}`;
  }
  return `${prefix}${plural(Math.floor(minutes / MinutesPerDay), 'day')}`;
}

/** Defines where a next run stands against its time: ahead, passed, or passed by `NextRunLateMs` or more. */
export const NextRunTiming = {
  /** Refers to the scheduled timing. */
  Scheduled: 'scheduled',
  /** Refers to the due timing. */
  Due: 'due',
  /** Refers to the late timing. */
  Late: 'late',
} as const;

export type NextRunTiming = (typeof NextRunTiming)[keyof typeof NextRunTiming];

/** How long past its time a next run waits before it reads `late` (minutes). */
const NextRunLateMinutes = 15;

/** How long past its time a next run waits before it reads `late`: 15 minutes (ms). */
export const NextRunLateMs = NextRunLateMinutes * MillisecondsPerMinute;

/**
 * Where a next run stands: `scheduled` while its time is ahead, or when no time is known; `due` once it has passed;
 * `late` from 15 minutes past on. The words stay those of `nextPostFollowUpCaptureWords`.
 */
export function nextRunTiming(value?: string, now = new Date()): NextRunTiming {
  const at = instant(value);
  if (!at) return NextRunTiming.Scheduled;
  const late = now.getTime() - at.getTime();
  if (late < 0) return NextRunTiming.Scheduled;
  return late < NextRunLateMs ? NextRunTiming.Due : NextRunTiming.Late;
}

const monthShort = new Intl.DateTimeFormat(Locale, { month: 'short', timeZone: 'UTC' });

/** The year, month and day a stated value names, read from its own text so the viewer's time zone never moves it. */
function calendarPartsOf(value?: string) {
  const match = CalendarDateRegex.exec(value ?? '');
  if (!match) return undefined;
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = match[3] ? Number(match[3]) : undefined;
  if (month < 1 || month > MonthsPerYear || (day !== undefined && (day < 1 || day > MaxDayOfMonth))) return undefined;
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
  if (!date) return NoValue;
  return TimeOfDayRegex.test(value ?? '') ? `${fullDate.format(date)}, ${time.format(date)}` : fullDate.format(date);
}

/** The date a day of a 14-day trend stands for, oldest first, the last one today. */
export function trendDayOf(index: number, length: number, now = new Date()) {
  const date = new Date(now);
  date.setUTCDate(now.getUTCDate() - (length - 1 - index));
  return date;
}

/** A UTC calendar day (`2026-11-28`) as the trend reads it, `28 Nov`, or with its year, `28 Nov 2026`. */
export function utcDayOf(day: string, withYear = false) {
  const date = instant(`${day}T00:00:00Z`);
  if (!date) return day;
  return (withYear ? trendFullDate : trendDayMonth).format(date);
}

/** Reads an ISO-8601 duration (`PT6H`, `P1D`, `PT90M`) as minutes; nothing for an unreadable one. */
export function minutesOf(duration?: string) {
  const match = duration?.match(IsoDurationRegex);
  if (!match || (duration !== undefined && EmptyDurations.includes(duration))) return undefined;
  return (
    Number(match[1] ?? 0) * MinutesPerWeek +
    Number(match[2] ?? 0) * MinutesPerDay +
    Number(match[3] ?? 0) * MinutesPerHour +
    Number(match[4] ?? 0) +
    Number(match[5] ?? 0) / SecondsPerMinute
  );
}

/** An interval in words: `every 6 hours`, `every hour`, `daily`, `weekly`, `every 30 minutes`. */
export function intervalWords(duration?: string) {
  const minutes = minutesOf(duration);
  if (minutes === undefined) return 'on demand';
  if (minutes === MinutesPerWeek) return 'weekly';
  if (minutes === MinutesPerDay) return 'daily';
  if (minutes % MinutesPerDay === 0) return `every ${minutes / MinutesPerDay} days`;
  if (minutes === MinutesPerHour) return 'every hour';
  if (minutes % MinutesPerHour === 0) return `every ${minutes / MinutesPerHour} hours`;
  return `every ${Math.round(minutes)} minutes`;
}

/** The check choice a schedule matches: off, daily or weekly. */
export function checkChoiceOf(checkEvery?: string): CheckChoice {
  const minutes = minutesOf(checkEvery);
  if (minutes === undefined) return CheckChoice.Off;
  return minutes >= MinutesPerWeek ? CheckChoice.Weekly : CheckChoice.Daily;
}

/** The hours a capture schedule runs every, rounded to a whole hour. */
export function hoursOf(captureEvery?: string) {
  const minutes = minutesOf(captureEvery);
  return minutes === undefined ? undefined : Math.max(1, Math.round(minutes / MinutesPerHour));
}

/** How politely a source is read: `a page every 5 s`. */
export function paceWords(minDelayMs: number) {
  const seconds = Math.round(minDelayMs / PaceStepMs) / PaceStepsPerSecond;
  return `a page every ${seconds} s`;
}

/** Turns an engine code (`pageLimit`, `rateLimited`) into plain words. @internal */
function codeWords(code: string) {
  return code.replace(CamelCaseBoundary, '$1 $2').replace(WordSeparators, ' ').trim().toLowerCase();
}

/** Why a run stopped, in words: `5-page limit`. */
export function reasonWords(reason?: RunReasonType, maxPages?: number) {
  if (!reason) return undefined;
  if (reason === RunReasonType.PageLimit) return maxPages ? `${maxPages}-page limit` : 'page limit';
  if (reason === RunReasonType.Exhausted) return undefined;
  return codeWords(reason);
}

/**
 * The filter summary's words on the source lists (Sources, Available): `12 of 40 sources`, `12 / 40` when narrow; the
 * clear and filters names stay the SDK's.
 */
export const PostSourceListSummaryLabels = { match: '{matched} of {total} sources' } as const;

/** A source's state, as its pill reads. */
export const StateWords: Record<PostSourceOverviewState, string> = {
  [PostSourceOverviewState.Collecting]: 'collecting',
  [PostSourceOverviewState.Healthy]: 'healthy',
  [PostSourceOverviewState.NeedsAttention]: 'needs attention',
  [PostSourceOverviewState.Idle]: 'idle',
};

/** A run status in words. */
export function statusWords(status: PostSourcePostFollowUpCaptureStatus | RunModel['status']) {
  return status === RunStatus.Running ? 'running' : codeWords(status);
}

/**
 * What the last collection found, as one pill reads: `3 hours ago · +4 new · 23 found`. The pill's icon says `last
 * collection`, `found` counts the links the collection listed and `new` those never seen before. The last label names
 * outcomes such as `partial` or `failed`.
 */
export function lastPostFollowUpCaptureText(collection?: PostSourcePostFollowUpCaptureModel, now = new Date()) {
  if (!collection) return PostSourceControlLabels.NoCollectionYet;
  if (collection.status === RunStatus.Running) return 'collecting now';
  if (collection.status === RunStatus.Queued) return 'collection queued';
  const found = `${agoOf(collection.at, now)} · ${collection.newPosts ? `+${collection.newPosts}` : '0'} new · ${collection.found} found`;
  return collection.status === RunStatus.Completed ? found : `${found} · ${statusWords(collection.status)}`;
}

/**
 * How the last collection ended, when it stopped short: `partial · page limit`; nothing for a clean one. A reason that
 * says the same as the status (`cancelled · cancelled`) is dropped.
 */
export function lastPostFollowUpCaptureNote(collection?: PostSourcePostFollowUpCaptureModel) {
  if (
    !collection ||
    collection.status === RunStatus.Completed ||
    collection.status === RunStatus.Running ||
    collection.status === RunStatus.Queued
  )
    return '';
  const status = statusWords(collection.status);
  const reason = collection.reasonType ? codeWords(collection.reasonType) : '';
  return [status, reason.toLowerCase() === status.toLowerCase() ? '' : reason].filter(Boolean).join(' · ');
}

/** The last-collection pill uses a dashed border when nothing was collected yet. */
export function lastPostFollowUpCaptureTone(collection?: PostSourcePostFollowUpCaptureModel): InertPillVariant {
  return collection ? InertPillVariant.Outline : InertPillVariant.Dashed;
}

/** How a source of this type is shown by its icon: its website, Telegram, Instagram or a social network. */
export function readMethodOf(type: string): ReadMethod {
  if (type === PostSourceType.Telegram) return ReadMethod.Telegram;
  if (type === PostSourceType.Instagram) return ReadMethod.Instagram;
  if (type === ReadMethod.Branch) return ReadMethod.Branch;
  if (SocialTypes.includes(type)) return ReadMethod.Social;
  return ReadMethod.Site;
}

/** The read method in words, for an icon's title. */
export const ReadMethodWords: Record<ReadMethod, string> = {
  site: 'read from its website',
  telegram: 'read from Telegram',
  instagram: 'read from Instagram',
  social: 'read from a social network',
  branch: 'a branch',
};

/** How the way a website is read sounds in an icon's title. */
export const PostSourceReadMethodWords: Record<PostSourceReadMethod, string> = {
  page: 'a page',
  sitemap: 'its sitemap',
  feed: 'a feed',
  api: 'an API',
};

/** An icon's title: the type's words, and for a website how it is read: `read from its website, from a feed`. */
export function readMethodTitleOf(type: string, readMethod?: string) {
  const title = ReadMethodWords[readMethodOf(type)];
  const way =
    readMethod && readMethod in PostSourceReadMethodWords
      ? PostSourceReadMethodWords[readMethod as PostSourceReadMethod]
      : '';
  return type === PostSourceType.Web && way ? `${title}, from ${way}` : title;
}

/** The label a failure's kind reads as, beside its own sentence. @internal */
const OutcomeWords: Readonly<Partial<Record<FetchOutcomeType, string>>> = {
  [FetchOutcomeType.FetchTimeout]: 'timed out',
  [FetchOutcomeType.Challenge]: 'bot check',
  [FetchOutcomeType.Blocked]: 'blocked',
  [FetchOutcomeType.RateLimited]: 'rate limited',
  [FetchOutcomeType.HttpError]: 'site error',
};

/** A failure's kind as a short label: `fetchTimeout` gives `timed out`. */
export function outcomeWords(outcome: FetchOutcomeType) {
  return OutcomeWords[outcome] ?? codeWords(outcome);
}

/** Makes one sentence of a message: a capital first letter and a closing stop. @internal */
function sentence(text: string) {
  const trimmed = text.trim();
  if (!trimmed) return '';
  const capital = trimmed.charAt(0).toUpperCase() + trimmed.slice(1);
  return SentenceEnd.test(capital) ? capital : `${capital}.`;
}

/** A run's problem split in two: the failure's kind as a small label, and its message as its own sentence. */
export function runProblem(run: Pick<RunModel, 'fetchOutcomeType' | 'message' | 'status'>) {
  if (!run.fetchOutcomeType && !run.message) return undefined;
  return {
    label: run.fetchOutcomeType ? outcomeWords(run.fetchOutcomeType) : statusWords(run.status),
    sentence: run.message ? sentence(run.message) : '',
  };
}

/** The part of a post a changed field names. @internal */
const FieldWords: Readonly<Record<string, string>> = {
  title: 'the title',
  text: 'the text',
  type: 'the kind',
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

/** What a revision changed, in words: `created` reads `first collection`, fields `the place and the dates changed`. */
export function updatedWords(updatedFields: readonly string[]) {
  if (!updatedFields.length) return 'no recorded change';
  if (updatedFields.includes('created')) return 'first collection';
  const parts = [...new Set(updatedFields.map((field) => FieldWords[field] ?? codeWords(field)))];
  const list = parts.length > 1 ? `${parts.slice(0, -1).join(', ')} and ${parts.at(-1)}` : parts[0]!;
  return `${list} changed`;
}

/** A source's address without its scheme, a leading `www.` and a closing slash: `example.uz/events`. */
export function addressOf(url: string) {
  return url.replace(AddressPrefix, '').replace(TrailingSlash, '');
}

/**
 * An image address the console may draw: a public web address, or an inline raster or SVG image. Anything else —
 * another scheme, embedded credentials, an unreadable value — gives nothing, so no image block shows.
 */
export function imageSrcOf(value?: string) {
  if (!value) return undefined;
  if (PostSourceAssetPath.test(value)) return value;
  if (ImageDataUrl.test(value)) return value;
  try {
    const url = new URL(value);
    return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password ? url.href : undefined;
  } catch {
    return undefined;
  }
}

/** The Overview's lines that stand alone: the healthy attention line, the worker row and the load states. */
export const OverviewWords = {
  NothingNeedsAttention: 'Nothing needs attention',
  WorkerOff: 'The SCFD worker is off on this server · queued runs wait',
  /** The accessible name of the attention rows about the whole source, which carry no heading. */
  WholePostSource: 'Whole source',
  Checking: 'Checking what needs you…',
  SummaryFailed: 'Could not check what needs you.',
  SummaryUnavailable: 'This server does not report what needs you.',
  Retry: 'Retry',
  Activity: 'Activity',
  LoadingActivity: 'Loading activity…',
  ActivityFailed: 'Could not load the activity.',
  FewerNewPosts: 'Fewer new posts',
  MoreNewPosts: 'More',
  FailedRun: 'A run failed',
} as const;

/** The Overview's Categories panel: its heading and the lines it shows in place of its tiles. */
export const CategoryWords = {
  Heading: 'Categories',
  Reading: 'Reading this source’s categories…',
  Failed: 'Could not read this source’s categories.',
  Retry: 'Retry',
  None: 'This source lists no categories.',
} as const;

/** The name a severity glyph reads to a screen reader. */
export const SeverityWords = { danger: 'Problem', warning: 'Warning' } as const;

/** The link an attention row ends with: the tab that owns the problem. */
export const AttentionTabWords = { pipelines: 'Pipelines', runs: 'Runs', settings: 'Settings' } as const;

/** A span in compact units: `5 min`, `2 h 10 min`, `3 d`; whole days drop their hours. @internal */
function spanWords(minutes: number, withMinutes = true) {
  if (minutes < MinutesPerHour) return `${minutes} min`;
  if (minutes < MinutesPerDay) {
    const rest = minutes % MinutesPerHour;
    return `${Math.floor(minutes / MinutesPerHour)} h${withMinutes && rest ? ` ${rest} min` : ''}`;
  }
  return `${Math.floor(minutes / MinutesPerDay)} d`;
}

/** How long ago something was, compact: `just now`, `5 min`, `3 h`, `2 d`. */
export function shortAgeOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return NoValue;
  const minutes = Math.floor((now.getTime() - date.getTime()) / MillisecondsPerMinute);
  return minutes < 1 ? 'just now' : spanWords(minutes, false);
}

/**
 * How long a run took, from its start to its end: `took 40 s`, `took 4 min`, `took 1 h 5 min`; nothing until both
 * times are known.
 */
export function tookWords(startedAt?: string, finishedAt?: string) {
  const start = instant(startedAt);
  const end = instant(finishedAt);
  if (!start || !end) return undefined;
  const seconds = Math.max(0, Math.round((end.getTime() - start.getTime()) / MillisecondsPerSecond));
  return seconds < SecondsPerMinute ? `took ${seconds} s` : `took ${spanWords(Math.round(seconds / SecondsPerMinute))}`;
}

/** How long until something is due, rounded up to the next minute: `in 5 min`, `in 2 h 10 min`, `in 3 d`. */
export function dueInWords(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return undefined;
  return `in ${spanWords(Math.max(1, Math.ceil((date.getTime() - now.getTime()) / MillisecondsPerMinute)))}`;
}

/**
 * Why a run stopped, only when that says more than its status: a `cancelled` run's `cancelled` reason is dropped, and
 * a `partial` run's `pageLimit` reads `page limit`.
 */
export function distinctReasonWords(
  status: PostSourcePostFollowUpCaptureStatus | RunModel['status'],
  reason?: RunReasonType,
) {
  const words = reasonWords(reason);
  return words && words.toLowerCase() !== statusWords(status).toLowerCase() ? words : undefined;
}

/**
 * What an attention row's fact names: its stage and that stage's backlog, split into the items queued and those that
 * failed. Its section is the group heading.
 */
export interface AttentionNames {
  readonly stage?: string;
  readonly pending?: number;
  readonly failed?: number;
}

/**
 * One problem in one line, without its section, which heads the row's group: `Post Preview Capture failed · rate limited`,
 * `Post FollowUp Capture backlog · 12 queued · 3 failed`, `3 failures in a row`, `Reading is paused · rate limited`. A
 * reason that says the same as the status is dropped; a backlog names its failed items only when there are some.
 */
export function attentionFact(row: PostSourceAttentionModel, names: AttentionNames = {}) {
  const stage = names.stage ?? 'A stage';
  const why = (reason?: string) => (reason ? ` · ${reason}` : '');
  const count = row.count ?? 1;
  switch (row.type) {
    case AttentionKind.StageFailed:
      return `${stage} failed${why(row.reasonType && outcomeWords(row.reasonType))}`;
    case AttentionKind.Backlog: {
      const failed = names.failed ?? 0;
      return `${names.stage ?? 'Post FollowUp Capture'} backlog · ${names.pending ?? row.count ?? 0} queued${failed > 0 ? ` · ${failed} failed` : ''}`;
    }
    case AttentionKind.ConsecutiveFailures:
      return `${plural(count, 'failure')} in a row`;
    case AttentionKind.HostPaused:
      return `Reading is paused${why(row.reasonType && outcomeWords(row.reasonType))}`;
    case AttentionKind.Refusal:
      return `The site refused a read${why(row.reasonType && outcomeWords(row.reasonType))}`;
    case AttentionKind.RunsNeedAttention:
      return `${plural(count, 'run')} ${count === 1 ? 'needs' : 'need'} attention`;
    default:
      return codeWords(String(row.type));
  }
}

/** An attention row's age: `3 h` ago, or `for 1 h 40 min` while a pause lasts; nothing without a time. */
export function attentionAgeOf(value?: string, now = new Date()) {
  const date = instant(value);
  if (!date) return undefined;
  return date.getTime() > now.getTime() ? `for ${dueInWords(value, now)!.slice(3)}` : shortAgeOf(value, now);
}
