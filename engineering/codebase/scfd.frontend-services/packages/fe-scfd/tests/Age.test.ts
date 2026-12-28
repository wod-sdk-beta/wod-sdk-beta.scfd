import { describe, expect, it } from 'vitest';
import { formatAge, formatAgo, formatShortAge, type AgeWords } from '../src/to-extract/foundation/formatters/Age';

/** Words no console writes, so an age that spells its own would show. */
const words: AgeWords & { seconds: (count: number) => string } = {
  justNow: 'maintenant',
  today: 'aujourdhui',
  seconds: (count) => `${count}s`,
  minutes: (count) => `${count}mn`,
  hours: (count) => `${count}hr`,
  days: (count) => `${count}j`,
  months: (count) => `${count}mo`,
  years: (count) => `${count}an`,
  ago: (age) => `il y a ${age}`,
};

const now = new Date('2026-11-12T12:00:00Z');
const before = (seconds: number) => new Date(now.getTime() - seconds * 1000).toISOString();
const age = (value: string, at = now, timeZone = 'UTC') => formatAge(value, at, timeZone, words);

describe('formatAge', () => {
  it.each([
    [0, 'maintenant'],
    [59, 'maintenant'],
    [60, '1mn'],
    [3599, '59mn'],
    [3600, '1hr'],
    [86_399, '23hr'],
    [86_400, '1j'],
    [-1, 'maintenant'],
    [-86_400 * 40, 'maintenant'],
  ])('reads %i seconds back as %s', (seconds, expected) => {
    expect(age(before(seconds))).toBe(expected);
  });

  it('counts a month once the month’s last day covers the day it started on', () => {
    const start = '2026-01-31T10:00:00Z';
    expect(age(start, new Date('2026-02-28T09:59:59Z'))).toBe('27j');
    expect(age(start, new Date('2026-02-28T10:00:00Z'))).toBe('1mo');
  });

  it('turns twelve months into a year, a leap day included', () => {
    const start = '2024-02-29T10:00:00Z';
    expect(age(start, new Date('2025-02-28T09:59:59Z'))).toBe('11mo');
    expect(age(start, new Date('2025-02-28T10:00:00Z'))).toBe('1an');
  });

  it('counts calendar months on the clocks of the zone given', () => {
    const start = '2026-02-28T20:00:00Z';
    const at = new Date('2026-03-28T20:00:00Z');
    expect(age(start, at, 'UTC')).toBe('1mo');
    // In Tokyo these are 1 March and 29 March.
    expect(age(start, at, 'Asia/Tokyo')).toBe('28j');
  });

  it('counts a day without a time in whole days of the zone given', () => {
    const at = new Date('2026-11-12T03:00:00Z');
    expect(age('2026-11-11', at, 'Pacific/Kiritimati')).toBe('1j');
    expect(age('2026-11-11', at, 'Pacific/Pago_Pago')).toBe('aujourdhui');
    expect(age('2026-12-31', at, 'UTC')).toBe('aujourdhui');
  });

  it('reads nothing from a missing or unreadable value', () => {
    expect(formatAge(undefined, now, 'UTC', words)).toBeUndefined();
    expect(age('soon')).toBeUndefined();
  });
});

describe('formatAgo', () => {
  it('words a length as a time past and leaves a named moment alone', () => {
    expect(formatAgo(before(300), now, 'UTC', words)).toBe('il y a 5mn');
    expect(formatAgo(before(0), now, 'UTC', words)).toBe('maintenant');
    expect(formatAgo('2026-11-12', now, 'UTC', words)).toBe('aujourdhui');
    expect(formatAgo('2026-11-11', now, 'UTC', words)).toBe('il y a 1j');
    expect(formatAgo('soon', now, 'UTC', words)).toBeUndefined();
  });
});

describe('formatShortAge', () => {
  it.each([
    [-60, 'maintenant'],
    [0, 'maintenant'],
    [59, 'maintenant'],
    [60, '1mn'],
    [5400, '1hr'],
    [86_400, '1j'],
    [86_400 * 45, '45j'],
  ])('reads %i seconds back as %s', (seconds, expected) => {
    expect(formatShortAge(before(seconds), now, 'Europe/London', words)).toBe(expected);
  });
});
