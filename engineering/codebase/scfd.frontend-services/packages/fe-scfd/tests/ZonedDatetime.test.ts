import { describe, expect, it } from 'vitest';
import { instantOf, isDayOnly } from '../src/to-extract/foundation/datetime/IsoInstant';
import { instantAt, wallClockIn } from '../src/to-extract/foundation/datetime/WallClock';
import { isoWeekdayOf, Weekday, WeekFromMonday } from '../src/to-extract/foundation/datetime/Weekday';

const iso = (value: string | undefined, timeZone: string) => instantOf(value, timeZone)?.toISOString();

describe('instantOf', () => {
  it('starts a day without a time at midnight of the zone given', () => {
    expect(iso('2026-11-21', 'UTC')).toBe('2026-11-21T00:00:00.000Z');
    expect(iso('2026-11-21', 'Asia/Tokyo')).toBe('2026-11-20T15:00:00.000Z');
    expect(iso('2026-11-21', 'Asia/Kathmandu')).toBe('2026-11-20T18:15:00.000Z');
    expect(iso('2026-11-21', 'Pacific/Pago_Pago')).toBe('2026-11-21T11:00:00.000Z');
  });

  it('reads a time with no offset on the zone’s clocks and leaves one with an offset alone', () => {
    expect(iso('2026-11-21T09:30', 'Asia/Tokyo')).toBe('2026-11-21T00:30:00.000Z');
    expect(iso('2026-11-21 09:30:15.5', 'UTC')).toBe('2026-11-21T09:30:15.500Z');
    expect(iso('2026-11-21T09:30:00+05:00', 'Asia/Tokyo')).toBe('2026-11-21T04:30:00.000Z');
  });

  it('moves a skipped time ahead by the gap and takes a repeated one the first time', () => {
    expect(iso('2026-03-08T02:30', 'America/New_York')).toBe('2026-03-08T07:30:00.000Z');
    expect(iso('2026-11-01T01:30', 'America/New_York')).toBe('2026-11-01T05:30:00.000Z');
    // Santiago skips the midnight this day starts with.
    expect(iso('2026-09-06', 'America/Santiago')).toBe('2026-09-06T04:00:00.000Z');
  });

  it('reads nothing from a missing or unreadable value', () => {
    for (const value of [undefined, '', 'soon', '2026-13-01']) expect(instantOf(value, 'UTC')).toBeUndefined();
    expect(isDayOnly('2026-11-21')).toBe(true);
    expect(isDayOnly('2026-11-21T00:00:00Z')).toBe(false);
    expect(isDayOnly(undefined)).toBe(false);
  });
});

describe('wallClockIn', () => {
  it('holds the zone’s reading in its local fields, over the end of a year', () => {
    const wall = wallClockIn(new Date('2026-12-31T20:00:00.250Z'), 'Asia/Tokyo');
    expect([wall.getFullYear(), wall.getMonth(), wall.getDate(), wall.getHours(), wall.getMilliseconds()]).toEqual([
      2027, 0, 1, 5, 250,
    ]);
  });

  it('is undone by instantAt', () => {
    const instant = new Date('2026-06-15T13:45:30.000Z');
    const reading = new Date('2026-06-15T19:30:30.000Z');
    expect(instantAt(reading, 'Asia/Kathmandu').getTime()).toBe(instant.getTime());
    expect(wallClockIn(instant, 'Asia/Kathmandu').getHours()).toBe(19);
  });
});

describe('the week', () => {
  it('runs from Monday and numbers Sunday seven for ISO 8601', () => {
    expect(WeekFromMonday.map(isoWeekdayOf)).toEqual([1, 2, 3, 4, 5, 6, 7]);
    expect(WeekFromMonday.at(-1)).toBe(Weekday.Sunday);
  });
});
