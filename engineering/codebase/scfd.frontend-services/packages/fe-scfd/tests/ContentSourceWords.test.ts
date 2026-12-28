import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import LastPostFollowUpCapturePill from '../src/admin/scfdConsole/LastPostFollowUpCapturePill.vue';
import { runCountParts, runCounts, runKindWords } from '../src/admin/scfdConsole/PipelineActivity';
import { ageOf, agoOf, eventDatesOf, timingOf, tookWords } from '../src/admin/scfdConsole/DateWords';
import { attentionFact } from '../src/admin/scfdConsole/OverviewWords';
import { updatedWords } from '../src/admin/scfdConsole/RevisionWords';
import {
  checkChoiceOf,
  intervalWords,
  nextPostFollowUpCaptureWords,
  nextRunTiming,
  paceWords,
} from '../src/admin/scfdConsole/CollectionScheduleWords';
import { lastPostFollowUpCaptureNote, runProblem } from '../src/admin/scfdConsole/RunWords';
import { addressOf } from '../src/admin/scfdConsole/WebAddresses';
import { readMethodOf, readMethodTitleOf } from '../src/admin/scfdConsole/ContentSourceWords';
import type { RunModel, ContentSourceAttentionModel, ContentSourcePostFollowUpCaptureModel } from '../src/contracts';
import { FetchOutcomeType, RunReasonType } from '../src/contracts';

const run = (change: Partial<RunModel>): RunModel => ({
  id: 'r',
  pipelineId: 'p',
  type: 'capture',
  triggerType: 'schedule',
  isAttentionNeeded: false,
  status: 'completed',
  queuedAtUtc: '2026-11-10T08:00:00Z',
  captured: 4,
  unchanged: 0,
  discovered: 23,
  failed: 0,
  pages: 5,
  requests: 5,
  bytes: 1,
  ...change,
});

afterEach(() => {
  vi.useRealTimers();
});

/** The words of the last-collection pill, as it draws them. */
function pillText(collection?: ContentSourcePostFollowUpCaptureModel) {
  const pill = mount(LastPostFollowUpCapturePill, { props: collection ? { collection } : {} });
  const text = pill.text();
  pill.unmount();
  return text;
}

describe('source words', () => {
  it('shows a source address without its scheme, its www and its closing slash', () => {
    expect(addressOf('https://www.afisha.uz/')).toBe('afisha.uz');
    expect(addressOf('https://teplo.uz/chilonzor')).toBe('teplo.uz/chilonzor');
    expect(addressOf('https://t.me/afisha_uz')).toBe('t.me/afisha_uz');
    expect(addressOf('https://www.instagram.com/teplofest/')).toBe('instagram.com/teplofest');
  });

  it('draws a source by its type and names how a website is read in its title', () => {
    expect(readMethodOf('other')).toBe('site');
    expect(readMethodOf('telegram')).toBe('telegram');
    expect(readMethodOf('instagram')).toBe('instagram');
    for (const type of ['x', 'facebook', 'whatsApp', 'youTube', 'threads', 'tikTok']) {
      expect(readMethodOf(type)).toBe('social');
    }
    expect(readMethodTitleOf('other')).toBe('read from its website');
    expect(readMethodTitleOf('other', 'feed')).toBe('read from its website, from a feed');
    expect(readMethodTitleOf('other', 'sitemap')).toBe('read from its website, from its sitemap');
    expect(readMethodTitleOf('telegram', 'page')).toBe('read from Telegram');
  });

  it('splits a run problem into a short label and its own sentence', () => {
    expect(
      runProblem(
        run({ status: 'failed', fetchOutcomeType: FetchOutcomeType.FetchTimeout, message: 'the host did not answer' }),
      ),
    ).toEqual({
      label: 'timed out',
      sentence: 'The host did not answer.',
    });
    expect(runProblem(run({ status: 'partial', fetchOutcomeType: FetchOutcomeType.Challenge }))).toEqual({
      label: 'bot check',
      sentence: '',
    });
    expect(runProblem(run({}))).toBeUndefined();
  });

  it('reads schedules, paces and revisions in words', () => {
    expect(intervalWords('PT6H')).toBe('every 6 hours');
    expect(intervalWords('PT1H')).toBe('every hour');
    expect(intervalWords('P1D')).toBe('daily');
    expect(intervalWords('P7D')).toBe('weekly');
    expect(checkChoiceOf('P1D')).toBe('daily');
    expect(checkChoiceOf(undefined)).toBe('off');
    expect(paceWords(5000)).toBe('a page every 5 s');
    expect(updatedWords(['created'])).toBe('first collection');
    expect(updatedWords(['location', 'dates'])).toBe('the place and the dates changed');
  });

  it('writes the collection pill of a never-collected source', () => {
    expect(pillText()).toBe('no collection yet');
  });

  it('counts a run by its stage, its failed items marked, then why it stopped when that says more', () => {
    expect(
      runCounts(
        run({ type: 'postPreviewCapture', status: 'partial', completionReasonType: RunReasonType.PageLimit }),
        true,
      ),
    ).toBe('5 pages · 23 found · page limit');
    expect(
      runCountParts(
        run({ type: 'postFollowUpCapture', status: 'partial', captured: 3, unchanged: 2, failed: 4 }),
        true,
      ),
    ).toEqual([{ text: '3 captured' }, { text: '2 unchanged' }, { text: '4 failed', isFailure: true }]);
    expect(
      runCounts(
        run({
          type: 'postContentProcessing',
          captured: 6,
          unchanged: 1,
          completionReasonType: RunReasonType.Exhausted,
        }),
        true,
      ),
    ).toBe('6 processed · 1 unchanged');
    expect(
      runCounts(run({ newPosts: 2, status: 'cancelled', completionReasonType: RunReasonType.Cancelled }), true),
    ).toBe('2 new of 23 found · 2 updated');
    expect(
      runCounts(run({ type: 'postPreviewCapture', status: 'partial', completionReasonType: RunReasonType.PageLimit })),
    ).toBe('5 pages · 23 found');
  });

  it("names a stage in full words for a sentence and by its pipeline's initials where compact", () => {
    expect(runKindWords('postPreviewCapture')).toBe('post preview capture');
    expect(runKindWords('postPreviewCapture', true)).toBe('PPC');
    expect(runKindWords('postFollowUpCapture', true)).toBe('PFC');
    expect(runKindWords('postContentProcessing', true)).toBe('PCP');
    expect(runKindWords('refresh', true)).toBe('refresh');
    expect(runKindWords('capture')).toBe('collection');
    expect(runKindWords('capture', true)).toBe('collection');
  });

  it('says how long a run took, once it has a start and an end', () => {
    expect(tookWords('2026-11-10T08:00:00Z', '2026-11-10T08:00:40Z')).toBe('took 40 s');
    expect(tookWords('2026-11-10T08:00:00Z', '2026-11-10T08:04:10Z')).toBe('took 4 min');
    expect(tookWords('2026-11-10T08:00:00Z', '2026-11-10T09:05:00Z')).toBe('took 1 h 5 min');
    expect(tookWords('2026-11-10T08:00:00Z', undefined)).toBeUndefined();
  });

  it('words a backlog as queued and failed items, and a paused or refused read without engine words', () => {
    const backlog: ContentSourceAttentionModel = {
      type: 'backlog',
      severityLevel: 'warning',
      pipelineId: 'concerts',
      stageType: 'postFollowUpCapture',
      count: 12,
    };
    expect(attentionFact(backlog, { stage: 'Post FollowUp Capture', pending: 12, failed: 3 })).toBe(
      'Post FollowUp Capture backlog · 12 queued · 3 failed',
    );
    expect(attentionFact(backlog, { stage: 'Post FollowUp Capture', pending: 12, failed: 0 })).toBe(
      'Post FollowUp Capture backlog · 12 queued',
    );
    expect(attentionFact(backlog)).toBe('Post FollowUp Capture backlog · 12 queued');
    expect(
      attentionFact({ type: 'hostPaused', severityLevel: 'warning', reasonType: FetchOutcomeType.RateLimited }),
    ).toBe('Reading is paused · rate limited');
    expect(attentionFact({ type: 'refusal', severityLevel: 'danger', reasonType: FetchOutcomeType.Challenge })).toBe(
      'The site refused a read · bot check',
    );
  });

  it('rounds a collection countdown up to a minute and marks a due collection', () => {
    const now = new Date('2026-11-12T12:00:00Z');
    expect(nextPostFollowUpCaptureWords('2026-11-12T12:09:20Z', now)).toBe('Next collection in 10 min');
    expect(nextPostFollowUpCaptureWords('2026-11-12T13:20:00Z', now)).toBe('Next collection in 1 hour 20 min');
    expect(nextPostFollowUpCaptureWords('2026-11-12T12:00:00Z', now)).toBe('Next collection due');
  });

  it('says how late a passed run is in the compact words, from a minute on, in the attention rows age', () => {
    const now = new Date('2026-11-12T12:00:00Z');
    expect(nextPostFollowUpCaptureWords('2026-11-12T12:05:00Z', now, true)).toBe('5 min');
    expect(nextPostFollowUpCaptureWords('2026-11-12T11:59:30Z', now, true)).toBe('due');
    expect(nextPostFollowUpCaptureWords('2026-11-12T11:56:00Z', now, true)).toBe('due · 4 min late');
    expect(nextPostFollowUpCaptureWords('2026-11-12T09:00:00Z', now, true)).toBe('due · 3 h late');
    expect(nextPostFollowUpCaptureWords('2026-11-09T12:00:00Z', now, true)).toBe('due · 3 d late');
  });

  it('times a next run as scheduled while ahead, due once passed, and late from 15 minutes past', () => {
    const now = new Date('2026-11-12T12:00:00Z');
    expect(nextRunTiming('2026-11-12T12:00:01Z', now)).toBe('scheduled');
    expect(nextRunTiming('2026-11-12T15:00:00Z', now)).toBe('scheduled');
    expect(nextRunTiming('2026-11-12T12:00:00Z', now)).toBe('due');
    expect(nextRunTiming('2026-11-12T11:59:59Z', now)).toBe('due');
    expect(nextRunTiming('2026-11-12T11:46:00Z', now)).toBe('due');
    expect(nextRunTiming('2026-11-12T11:45:01Z', now)).toBe('due');
    expect(nextRunTiming('2026-11-12T11:45:00Z', now)).toBe('late');
    expect(nextRunTiming('2026-11-06T12:00:00Z', now)).toBe('late');
    expect(nextRunTiming(undefined, now)).toBe('scheduled');
    expect(nextRunTiming('not a time', now)).toBe('scheduled');
  });

  it('counts how long ago something happened, rounding down', () => {
    const now = new Date('2026-11-12T12:00:00Z');
    const ago = (value: string) => agoOf(value, now);
    expect(ago('2026-11-12T11:59:40Z')).toBe('just now');
    expect(ago('2026-11-12T11:55:00Z')).toBe('5 min ago');
    expect(ago('2026-11-12T11:00:00Z')).toBe('1 hour ago');
    expect(ago('2026-11-12T08:12:00Z')).toBe('3 hours ago');
    expect(ago('2026-11-11T11:00:00Z')).toBe('1 day ago');
    expect(ago('2026-11-10T08:00:00Z')).toBe('2 days ago');
    expect(ago('2026-09-01T08:00:00Z')).toBe('2 months ago');
    expect(ago('2025-11-13T08:00:00Z')).toBe('11 months ago');
    expect(ago('2025-11-12T08:00:00Z')).toBe('1 year ago');
    expect(ago('2023-11-01T08:00:00Z')).toBe('3 years ago');
    expect(agoOf(undefined, now)).toBe('—');
  });

  it('marks an event ongoing or finished only from its stated end, a day-only end running to the close of that day', () => {
    const now = new Date('2026-11-12T12:00:00Z');
    expect(timingOf('2026-10-01', '2026-11-30', now)).toBe('ongoing');
    expect(timingOf('2026-11-01', '2026-11-12', now)).toBe('ongoing');
    expect(timingOf('2026-11-01', '2026-11-11', now)).toBe('finished');
    expect(timingOf('2026-11-20', '2026-11-22', now)).toBeUndefined();
    expect(timingOf('2026-10-01', undefined, now)).toBeUndefined();
  });

  it('writes the last-collection pill as one short line, the icon standing for "last collection" and the tint for a partial one', () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date('2026-11-12T12:00:00Z'));
    const collection = (
      change: Partial<ContentSourcePostFollowUpCaptureModel>,
    ): ContentSourcePostFollowUpCaptureModel => ({
      runId: 'r',
      pipelineId: 'p',
      triggerType: 'schedule',
      at: '2026-11-12T08:12:00Z',
      status: 'completed',
      newPosts: 4,
      found: 23,
      ...change,
    });
    expect(pillText(collection({}))).toBe('3 h · 4 new');
    expect(pillText(collection({ status: 'partial', newPosts: 0 }))).toBe('3 h · 0 new · partial');
    expect(pillText(collection({ status: 'failed' }))).toBe('3 h · 4 new · failed');
    expect(pillText(collection({ status: 'interrupted' }))).toBe('3 h · 4 new · interrupted');
    expect(lastPostFollowUpCaptureNote(collection({ status: 'partial', reasonType: RunReasonType.PageLimit }))).toBe(
      'partial · page limit',
    );
    expect(lastPostFollowUpCaptureNote(collection({}))).toBe('');
    expect(lastPostFollowUpCaptureNote(collection({ status: 'cancelled', reasonType: RunReasonType.Cancelled }))).toBe(
      'cancelled',
    );
    expect(lastPostFollowUpCaptureNote(collection({ status: 'failed', reasonType: RunReasonType.TimeLimit }))).toBe(
      'failed · time limit',
    );
    // A run still going shows its state: its age and counts would read as a finished collection.
    for (const status of ['queued', 'running', 'paused'] as const) {
      expect(pillText(collection({ status }))).toBe(status);
      expect(lastPostFollowUpCaptureNote(collection({ status }))).toBe('');
    }
  });

  it('counts the same age without the word ago, for a label with its own icon', () => {
    const now = new Date('2026-11-12T12:00:00Z');
    expect(ageOf('2026-11-12T11:55:00Z', now)).toBe('5 min');
    expect(ageOf('2026-11-12T08:12:00Z', now)).toBe('3 hours');
    expect(ageOf('2026-11-11T11:00:00Z', now)).toBe('1 day');
    expect(ageOf('2025-11-12T08:00:00Z', now)).toBe('1 year');
    expect(ageOf('2026-11-12T11:59:50Z', now)).toBe('just now');
    expect(agoOf('2026-11-12T11:59:50Z', now)).toBe('just now');
  });

  it('switches from days to completed calendar months on the monthly anniversary', () => {
    const postedAt = new Date(2026, 6, 21, 8).toISOString();
    expect(ageOf(postedAt, new Date(2026, 7, 21, 7, 59))).toBe('30 days');
    expect(ageOf(postedAt, new Date(2026, 7, 21, 8))).toBe('1 month');
    expect(ageOf(postedAt, new Date(2026, 10, 14))).toBe('3 months');
    expect(ageOf(new Date(2026, 0, 31, 8).toISOString(), new Date(2026, 1, 28, 8))).toBe('1 month');
  });

  it('writes an event’s dates as one day or a range, with the year only when it is not this one', () => {
    const now = new Date('2026-11-12T12:00:00Z');
    const dates = (start?: string, end?: string) => eventDatesOf(start, end, now);
    expect(dates('2026-11-21')).toBe('21 Nov');
    expect(dates('2026-11-21T19:00', '2026-11-21')).toBe('21 Nov');
    expect(dates('2026-11-21', '2026-11-23')).toBe('21–23 Nov');
    expect(dates('2026-11-28T10:00', '2026-12-02')).toBe('28 Nov – 2 Dec');
    expect(dates('2026-12-28', '2027-01-03')).toBe('28 Dec – 3 Jan 2027');
    expect(dates('2026-12-30', '2027-01-01')).toBe('30 Dec – 1 Jan 2027');
    expect(dates('2025-12-28', '2026-01-03')).toBe('28 Dec – 3 Jan');
    expect(dates('2026-03-05', '2027-06-10')).toBe('5 Mar 2026 – 10 Jun 2027');
    expect(dates('2026-11-24', '2027-01-24')).toBe('24 Nov – 24 Jan 2027');
    expect(dates('2025-10-01', '2025-10-12')).toBe('1–12 Oct 2025');
    expect(dates('2027-03-05')).toBe('5 Mar 2027');
    expect(dates('2026-11')).toBe('Nov');
    expect(dates('2026-11-21', '2026-11-20')).toBe('21 Nov');
    expect(dates('2026-11-21', '2026-11')).toBe('21 Nov');
    expect(dates('2026-12-19T18:30:00+05:00')).toBe('19 Dec');
    expect(dates(undefined, '2026-11-23')).toBeUndefined();
    expect(dates('soon')).toBeUndefined();
  });
});
