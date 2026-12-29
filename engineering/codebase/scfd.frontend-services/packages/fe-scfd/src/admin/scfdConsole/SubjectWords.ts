import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import {
  type SubjectPostModel,
  type SubjectSummaryModel,
  type OccurrenceModel,
  type CadenceType,
  SubjectRoleType,
  type SubjectStatus,
  type SubjectType,
  DatePrecisionLevel,
  OccurrenceStatus,
} from '../../contracts';

import { wordsOfCode } from './CodeWords';
import { consoleTexts } from './ConsoleLanguage';
import { eventDatesOf } from './DateWords';
import { TimeFieldWidth } from '../../to-extract/foundation/datetime/TimeUnits';

/** The words of the subject pages in the language shown. @internal */
const texts = () => consoleTexts().subjects;

/** How often a subject runs, in words. */
export function cadenceWords(cadence: CadenceType) {
  return wordsOfCode(texts().cadences, cadence);
}

/** A subject type in words. */
export function subjectKindWords(type: SubjectType) {
  return wordsOfCode(texts().kinds, type);
}

/** Where a subject stands, in words. */
export function subjectStatusWords(status: SubjectStatus) {
  return wordsOfCode(texts().statuses, status);
}

/** A `yyyy-MM-dd` day at a precision: `Nov 2026` for a month, `2026` for a year, else the day's dates. */
function dayAt(value: string, precision: DatePrecisionLevel) {
  const [year, month] = value.split('-');
  if (precision === DatePrecisionLevel.Year) return year ? texts().yearAlone(year) : value;
  if (precision === DatePrecisionLevel.Month)
    return month ? texts().monthOfYear(texts().months.inDate[Number(month) - 1] ?? month, year!) : value;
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
  if (occurrence.isPredicted) return texts().predicted;
  return wordsOfCode(texts().occurrenceStatuses, occurrence.status);
}

/** A subject's counts in one line: `3 runs · 5 posts · 2 sources`. */
export function countsText(subject: Pick<SubjectSummaryModel, 'occurrences' | 'posts' | 'contentSources'>) {
  const { posts, sources } = consoleTexts().shared.counts;
  return [texts().runs(subject.occurrences), posts(subject.posts), sources(subject.contentSources)].join(' · ');
}

/** A post's role in words, with what an update changed: `update: dates, place`. */
export function roleWords(post: Pick<SubjectPostModel, 'roleType' | 'updates'>) {
  const { roles, updated, updates } = texts();
  return post.roleType === SubjectRoleType.Update && post.updates.length
    ? updated(post.updates.map((update) => wordsOfCode(updates, update)).join(', '))
    : wordsOfCode(roles, post.roleType);
}

/** A role's pill tone. */
export function roleTone(role: SubjectRoleType): InertPillVariant {
  if (role === SubjectRoleType.Announcement) return InertPillVariant.Info;
  if (role === SubjectRoleType.Update) return InertPillVariant.Warning;
  if (role === SubjectRoleType.Report) return InertPillVariant.Success;
  return InertPillVariant.Neutral;
}

/** The years a list of subjects covers, newest first. */
export function yearsOf(subjects: readonly Pick<SubjectSummaryModel, 'years'>[]) {
  return [...new Set(subjects.flatMap((subject) => subject.years.map((year) => year.year)))].sort((a, b) => b - a);
}

/** The month a `yyyy-MM-dd` day falls in, as a heading: `November 2026`. */
export function monthHeading(day: string) {
  const [year, month] = day.split('-');
  return texts().monthOfYear(texts().months.heading[Number(month) - 1] ?? month!, year!);
}

/** A local date as `yyyy-MM-dd`. */
export function isoDay(date: Date) {
  const pad = (value: number) => String(value).padStart(TimeFieldWidth, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}
