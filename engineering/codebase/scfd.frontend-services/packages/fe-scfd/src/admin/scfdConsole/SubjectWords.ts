import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import {
  type SubjectPostModel,
  type SubjectSummaryModel,
  type OccurrenceModel,
  type CadenceType,
  SubjectRoleType,
  DatePrecisionLevel,
  OccurrenceStatus,
  SubjectType,
} from '../../contracts';

import { eventDatesOf } from './ContentSourceWords';
import { TimeFieldWidth } from './TimeUnits';

/** Every dash. @internal */
const Dashes = /-/g;

const Months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** How often a subject runs, in words. */
export function cadenceWords(cadence: CadenceType) {
  const words: Record<string, string> = {
    annual: 'Every year',
    semiannual: 'Twice a year',
    quarterly: 'Every quarter',
    monthly: 'Every month',
    irregular: 'Irregular',
    unknown: 'Cadence unknown',
  };
  return words[cadence] ?? cadence;
}

/** A taxonomy key's last node, as words: `style-fashion/womens-fashion` reads `Womens fashion`. */
export function domainWords(key?: string) {
  const node = key?.split('/').at(-1);
  if (!node) return undefined;
  const words = node.replace(Dashes, ' ');
  return words.charAt(0).toUpperCase() + words.slice(1);
}

/** A subject type in words. */
export function subjectKindWords(type: SubjectType) {
  return type === SubjectType.Event ? 'event' : type === SubjectType.Listing ? 'listing' : type;
}

/** A `yyyy-MM-dd` day at a precision: `Nov 2026` for a month, `2026` for a year, else the day's dates. */
function dayAt(value: string, precision: DatePrecisionLevel) {
  const [year, month] = value.split('-');
  if (precision === DatePrecisionLevel.Year) return year ?? value;
  if (precision === DatePrecisionLevel.Month) return month ? `${Months[Number(month) - 1] ?? month} ${year}` : value;
  return undefined;
}

/** An occurrence's dates as precise as they are known: `21–23 Nov 2026`, `Oct 2026`, `2026`. */
export function occurrenceDates(
  occurrence: Pick<OccurrenceModel, 'starts' | 'ends' | 'precisionLevel'>,
  now = new Date(),
) {
  const coarse = dayAt(occurrence.starts, occurrence.precisionLevel);
  if (coarse) return coarse;
  return eventDatesOf(occurrence.starts, occurrence.ends, now) ?? occurrence.starts;
}

/** The tone of an occurrence's status. */
export function occurrenceTone(occurrence: Pick<OccurrenceModel, 'status' | 'isPredicted'>): InertPillVariant {
  if (occurrence.isPredicted) return InertPillVariant.Dashed;
  if (occurrence.status === OccurrenceStatus.Cancelled) return InertPillVariant.Danger;
  if (occurrence.status === OccurrenceStatus.Postponed) return InertPillVariant.Warning;
  if (occurrence.status === OccurrenceStatus.Held) return InertPillVariant.Neutral;
  return InertPillVariant.Success;
}

/** An occurrence's status in words; a predicted one reads `predicted`. */
export function occurrenceStatusWords(occurrence: Pick<OccurrenceModel, 'status' | 'isPredicted'>) {
  return occurrence.isPredicted ? 'predicted' : occurrence.status;
}

/** A subject's counts in one line: `3 runs · 5 posts · 2 sources`. */
export function countsText(subject: Pick<SubjectSummaryModel, 'occurrences' | 'posts' | 'contentSources'>) {
  const count = (value: number, word: string) => `${value} ${value === 1 ? word : `${word}s`}`;
  return [
    count(subject.occurrences, 'run'),
    count(subject.posts, 'post'),
    count(subject.contentSources, 'source'),
  ].join(' · ');
}

/** A post's role in words, with what an update changed: `update: dates, place`. */
export function roleWords(post: Pick<SubjectPostModel, 'roleType' | 'updates'>) {
  return post.roleType === SubjectRoleType.Update && post.updates.length
    ? `update: ${post.updates.join(', ')}`
    : post.roleType;
}

/** A role's pill tone. */
export function roleTone(role: SubjectRoleType): InertPillVariant {
  if (role === SubjectRoleType.Announcement) return InertPillVariant.Info;
  if (role === SubjectRoleType.Update) return InertPillVariant.Warning;
  if (role === SubjectRoleType.Report) return InertPillVariant.Success;
  return InertPillVariant.Neutral;
}

/** Groups posts by the year they are about, newest year first, keeping each year's order. */
export function postsByYear(posts: readonly SubjectPostModel[]) {
  const years = new Map<number, SubjectPostModel[]>();
  for (const post of posts) years.set(post.year, [...(years.get(post.year) ?? []), post]);
  return years;
}

/** The years a list of subjects covers, newest first. */
export function yearsOf(subjects: readonly Pick<SubjectSummaryModel, 'years'>[]) {
  return [...new Set(subjects.flatMap((subject) => subject.years.map((year) => year.year)))].sort((a, b) => b - a);
}

/** The month a `yyyy-MM-dd` day falls in, as a heading: `November 2026`. */
export function monthHeading(day: string) {
  const [year, month] = day.split('-');
  const names = [
    'January',
    'February',
    'March',
    'April',
    'May',
    'June',
    'July',
    'August',
    'September',
    'October',
    'November',
    'December',
  ];
  return `${names[Number(month) - 1] ?? month} ${year}`;
}

/** A local date as `yyyy-MM-dd`. */
export function isoDay(date: Date) {
  const pad = (value: number) => String(value).padStart(TimeFieldWidth, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}
