import { afterEach, describe, expect, it, vi } from 'vitest';

/** Day-only values, such as a post's stated publication day, as viewers in other time zones read them. */

afterEach(() => {
  vi.unstubAllEnvs();
  vi.resetModules();
});

/** Loads the word functions as a browser in `timeZone` would; their formatters are made on import. */
async function wordsIn(timeZone: string) {
  vi.stubEnv('TZ', timeZone);
  vi.resetModules();
  return import('../src/admin/scfdConsole/ContentSourceWords');
}

describe.each(['America/New_York', 'Asia/Tashkent', 'UTC'])('a day without a time, read in %s', (timeZone) => {
  it('is that day', async () => {
    const { dateOf, dateTimeOf } = await wordsIn(timeZone);
    expect(dateOf('2026-12-23')).toBe('23 Dec 2026');
    expect(dateTimeOf('2026-12-23')).toBe('23 Dec 2026');
  });

  it('has an age in days, never in hours nobody stated', async () => {
    const { agoOf } = await wordsIn(timeZone);
    const morning = new Date(2026, 11, 23, 8);
    expect(agoOf('2026-12-23', morning)).toBe('today');
    expect(agoOf('2026-12-22', morning)).toBe('1 day ago');
    expect(agoOf('2026-12-24', morning)).toBe('today');
  });
});
