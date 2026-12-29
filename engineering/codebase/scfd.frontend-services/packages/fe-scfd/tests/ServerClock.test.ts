import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { consoleNow } from '../src/admin/scfdConsole/ConsoleClock';
import { ageOf, dueInWords } from '../src/admin/scfdConsole/DateWords';
import { createScfdClient } from '../src/kit';

/** What the device reads; the server's time is stated against it. */
const Device = new Date('2026-11-28T12:00:00Z');
const Hour = 3_600_000;

/** Reads one answer through a client of the kit, stamped `skewMs` from the device's time and `tookMs` on its way. */
async function answer(skewMs: number, headers: Record<string, string> = {}, tookMs = 0) {
  const client = createScfdClient({
    fetch: async () => {
      const stamp = new Date(Date.now() + skewMs + tookMs).toUTCString();
      vi.setSystemTime(Date.now() + tookMs);
      return Response.json({ data: [] }, { headers: { Date: stamp, ...headers } });
    },
  });
  await client.listContentSources();
  vi.setSystemTime(Device);
}

/** How far the console's time stands from the device's (ms). */
const offset = () => consoleNow().getTime() - Date.now();

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(Device);
  await answer(0);
});
afterEach(() => vi.useRealTimers());

describe('the console clock against the server’s', () => {
  it('counts ages and due times by the server when the device is two hours ahead', async () => {
    const posted = '2026-11-28T09:50:00Z';
    const due = '2026-11-28T10:05:00Z';
    expect(ageOf(posted)).toBe('2 hours');
    await answer(-2 * Hour);
    // Half a second is what the header's whole seconds drop on average.
    expect(offset()).toBe(-2 * Hour + 500);
    expect(ageOf(posted)).toBe('10 min');
    expect(dueInWords(due)).toBe('in 5 min');
  });

  it('leaves a clock within thirty seconds of the server as it is', async () => {
    await answer(29_000);
    expect(offset()).toBe(0);
    await answer(31_000);
    expect(offset()).toBe(31_500);
    await answer(-10_000);
    expect(offset()).toBe(0);
  });

  it.each([
    [{ Age: '12' }],
    [{ 'Cache-Control': 'private, max-age=60' }],
    [{ 'Cache-Control': 'public, immutable' }],
    [{ 'Last-Modified': 'Sat, 28 Nov 2026 09:00:00 GMT' }],
    [{ Expires: 'Sun, 29 Nov 2026 09:00:00 GMT' }],
  ])('takes no time from an answer a cache may have held: %o', async (headers) => {
    await answer(Hour);
    await answer(-Hour, headers);
    expect(offset()).toBe(Hour + 500);
  });

  it.each([
    [{ 'Cache-Control': 'no-cache', 'Last-Modified': 'Sat, 28 Nov 2026 09:00:00 GMT' }],
    [{ 'Cache-Control': 'no-store, max-age=60' }],
    [{ 'Cache-Control': 'max-age=0, must-revalidate' }],
  ])('takes the time from an answer a cache must ask about first: %o', async (headers) => {
    await answer(Hour, headers);
    expect(offset()).toBe(Hour + 500);
  });

  it('takes no time from a slow answer, or one that names none', async () => {
    await answer(Hour);
    await answer(-Hour, {}, 31_000);
    await answer(-Hour, { Date: '' });
    expect(offset()).toBe(Hour + 500);
  });
});
