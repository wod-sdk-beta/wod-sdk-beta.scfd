/** The least difference applied (ms): half of a minute, the finest unit the console writes. */
const SkewThresholdMs = 30_000;

/** What the `Date` header drops on average, as it names whole seconds (ms). */
const HeaderTruncationMs = 500;

/** A cache must ask the server before it answers again, so the answer's `Date` is current. */
const RevalidatedControl = /no-store|no-cache/;

/** A cache may answer again, the old `Date` and all, without asking the server. */
const ReusableControl = /max-age=[1-9]|immutable/;

let offsetMs = 0;

/** How far the server's clock is ahead of this device's (ms); zero while they agree or before an answer says. */
export function serverClockOffsetMs(): number {
  return offsetMs;
}

/** Takes the server's time from an answer just received; a slow or a cacheable one says nothing. */
export function readServerClock(headers: Headers, askedAt: number): void {
  const receivedAt = Date.now();
  const stampedAt = Date.parse(headers.get('Date') ?? '');
  // A slow answer, or one a sleeping tab read late, cannot be placed in time.
  if (Number.isNaN(stampedAt) || receivedAt - askedAt > SkewThresholdMs || mayBeCached(headers)) return;
  const offset = stampedAt + HeaderTruncationMs - receivedAt;
  offsetMs = Math.abs(offset) > SkewThresholdMs ? offset : 0;
}

/** Whether a cache may have held the answer: a proxy dates its own with `Age`, a browser reuses what allows it. */
function mayBeCached(headers: Headers): boolean {
  if (headers.has('Age')) return true;
  const control = headers.get('Cache-Control') ?? '';
  if (RevalidatedControl.test(control)) return false;
  return ReusableControl.test(control) || headers.has('Expires') || headers.has('Last-Modified');
}
