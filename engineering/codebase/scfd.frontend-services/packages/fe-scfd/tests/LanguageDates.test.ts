import { describe, expect, it } from 'vitest';
import {
  formatCalendarDay,
  formatClock,
  formatDate,
  formatDateRange,
  formatDateTime,
  formatWhen,
} from '../src/to-extract/foundation/i18n/DateFormatters';

const now = new Date('2026-11-13T12:00:00Z');
const plain = (text: string | undefined) => text?.replace(/\u00a0/g, ' ').replace(/\u2011/g, '-');

/** One date in every form the console writes it. */
function datesIn(locale: string, today: string, yesterday: string) {
  const words = { today, yesterday };
  return [
    formatClock('2026-11-09T13:12:00Z', now, 'UTC', locale),
    formatWhen('2026-11-13T09:05:00Z', now, 'UTC', locale, words),
    formatWhen('2026-11-12T09:05:00Z', now, 'UTC', locale, words),
    formatWhen('2025-05-09T09:05:00Z', now, 'UTC', locale, words),
    formatDate('2026-11-21', 'UTC', locale),
    formatDateTime('2026-11-21T17:00:00Z', 'UTC', locale),
    formatCalendarDay('2026-11-28', locale, false),
    formatDateRange('2026-11-21', '2026-11-23', now, 'UTC', locale),
    formatDateRange('2026-11-28', '2026-12-02', now, 'UTC', locale),
    formatDateRange('2026-12-28', '2027-01-03', now, 'UTC', locale),
    formatDateRange('2027-03', undefined, now, 'UTC', locale),
  ].map(plain);
}

describe('dates by language', () => {
  it('writes Russian months in the genitive after a day', () => {
    expect(datesIn('ru-RU', 'сегодня', 'вчера')).toEqual([
      '9 ноября, 13:12',
      'сегодня, 09:05',
      'вчера, 09:05',
      '9 мая 2025, 09:05',
      '21 ноября 2026',
      '21 ноября 2026, 17:00',
      '28 ноября',
      '21–23 ноября',
      '28 ноября – 2 декабря',
      '28 декабря – 3 января 2027',
      'март 2027',
    ]);
  });

  it('writes Uzbek dates with their own month names and the year in front', () => {
    expect(datesIn('uz-Latn-UZ', 'bugun', 'kecha')).toEqual([
      '9-noyabr, 13:12',
      'bugun, 09:05',
      'kecha, 09:05',
      '2025-yil 9-may, 09:05',
      '2026-yil 21-noyabr',
      '2026-yil 21-noyabr, 17:00',
      '28-noyabr',
      '21–23-noyabr',
      '28-noyabr – 2-dekabr',
      '28-dekabr – 2027-yil 3-yanvar',
      '2027-yil mart',
    ]);
    // Neither hyphen lets a line end after it.
    expect(formatDate('2026-11-21', 'UTC', 'uz-Latn-UZ')).toBe('2026\u2011yil 21\u2011noyabr');
  });
});
