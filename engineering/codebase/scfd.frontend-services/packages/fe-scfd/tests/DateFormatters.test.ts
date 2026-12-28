import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  formatCalendarDay,
  formatClock,
  formatDate,
  formatDateRange,
  formatDateTime,
  formatWhen,
} from '../src/to-extract/foundation/i18n/DateFormatters';

const words = { today: 'heute', yesterday: 'gestern' };
const when = (value: string, now: string, timeZone: string) =>
  formatWhen(value, new Date(now), timeZone, 'en-GB', words);

afterEach(() => {
  vi.unstubAllEnvs();
});

describe('formatClock', () => {
  it('drops the day only when it is today on the clocks of the zone given', () => {
    const now = new Date('2026-11-13T01:00:00Z');
    expect(formatClock('2026-11-12T20:00:00Z', now, 'UTC', 'en-GB')).toBe('12 Nov 20:00');
    expect(formatClock('2026-11-12T20:00:00Z', now, 'Asia/Tokyo', 'en-GB')).toBe('05:00');
    expect(formatClock(undefined, now, 'UTC', 'en-GB')).toBeUndefined();
  });

  it('writes the same whatever zone the machine is in', () => {
    const now = new Date('2026-11-13T12:00:00Z');
    for (const machine of ['Pacific/Kiritimati', 'America/Santiago']) {
      vi.stubEnv('TZ', machine);
      expect(formatClock('2026-11-12T20:00:00Z', now, 'America/New_York', 'en-GB')).toBe('12 Nov 15:00');
    }
  });
});

describe('formatWhen', () => {
  it('names today and yesterday, across the end of a month and of a year', () => {
    expect(when('2026-03-01T00:00:00Z', '2026-03-01T08:00:00Z', 'UTC')).toBe('heute 00:00');
    expect(when('2026-02-28T23:59:00Z', '2026-03-01T08:00:00Z', 'UTC')).toBe('gestern 23:59');
    expect(when('2026-12-31T10:00:00Z', '2027-01-01T08:00:00Z', 'UTC')).toBe('gestern 10:00');
    expect(when('2026-12-30T10:00:00Z', '2027-01-01T08:00:00Z', 'UTC')).toBe('30 Dec 2026 10:00');
    expect(when('2026-02-27T10:00:00Z', '2026-03-01T08:00:00Z', 'UTC')).toBe('27 Feb 10:00');
  });

  it('judges the day on the clocks of the zone given', () => {
    expect(when('2026-11-12T01:00:00Z', '2026-11-12T12:00:00Z', 'America/New_York')).toBe('gestern 20:00');
    expect(when('2026-11-12T01:00:00Z', '2026-11-12T12:00:00Z', 'Asia/Kathmandu')).toBe('heute 06:45');
  });
});

describe('formatDate and formatDateTime', () => {
  it.each(['Pacific/Kiritimati', 'Pacific/Pago_Pago', 'America/Santiago'])('keep a stated day in %s', (timeZone) => {
    // In Santiago this day has no midnight: its clocks go from 00:00 to 01:00.
    expect(formatDate('2026-09-06', timeZone, 'en-GB')).toBe('6 Sept 2026');
    expect(formatDateTime('2026-09-06', timeZone, 'en-GB')).toBe('6 Sept 2026');
  });

  it('add the time only to a value that states one', () => {
    expect(formatDateTime('2026-11-21T12:00:00Z', 'Europe/London', 'en-GB')).toBe('21 Nov 2026, 12:00');
    expect(formatDate('2026-12-31T23:00:00Z', 'Asia/Tokyo', 'en-GB')).toBe('1 Jan 2027');
    expect(formatDate('soon', 'UTC', 'en-GB')).toBeUndefined();
    expect(formatDateTime('', 'UTC', 'en-GB')).toBeUndefined();
  });

  it('write the month in the locale given', () => {
    expect(formatDate('2026-11-21', 'UTC', 'de-DE')).toContain('Nov');
    expect(formatDate('2026-11-21', 'UTC', 'ru-RU')).toContain('нояб');
  });
});

describe('formatCalendarDay', () => {
  it('writes a day no zone moves, with its year when asked', () => {
    vi.stubEnv('TZ', 'Pacific/Pago_Pago');
    expect(formatCalendarDay('2026-11-28', 'en-GB', false)).toBe('28 Nov');
    expect(formatCalendarDay('2026-11-28', 'en-GB', true)).toBe('28 Nov 2026');
    expect(formatCalendarDay('soon', 'en-GB', true)).toBeUndefined();
  });
});

describe('formatDateRange', () => {
  const range = (start?: string, end?: string, timeZone = 'UTC') =>
    formatDateRange(start, end, new Date('2026-12-31T23:00:00Z'), timeZone, 'en-GB');

  it('writes one day, a range inside a month and one over its end', () => {
    expect(range('2026-02-28', '2026-02-28')).toBe('28 Feb');
    expect(range('2026-02-27', '2026-02-28')).toBe('27–28 Feb');
    expect(range('2026-02-28', '2026-03-01')).toBe('28 Feb – 1 Mar');
    expect(range('2026-03-01', '2026-02-28')).toBe('1 Mar');
    expect(range('2026-11')).toBe('Nov');
    expect(range('2026-13-01')).toBeUndefined();
    expect(range(undefined, '2026-02-28')).toBeUndefined();
  });

  it('adds the year against the current year of the zone given', () => {
    expect(range('2026-11-21', undefined, 'UTC')).toBe('21 Nov');
    expect(range('2026-11-21', undefined, 'Asia/Tokyo')).toBe('21 Nov 2026');
  });
});
