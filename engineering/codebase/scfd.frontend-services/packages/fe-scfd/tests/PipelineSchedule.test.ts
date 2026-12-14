import { describe, expect, it } from 'vitest';
import {
  autoOffWords,
  calendarCron,
  defaultCalendar,
  durationWords,
  gapWords,
  minimumInterval,
  parallelWords,
  postBatchLimit,
  readCalendar,
  scheduleWords,
  TriggerWords,
  walkWords,
} from '../src/admin/scfdConsole/PipelineSchedule';
import { clockOf } from '../src/admin/scfdConsole/ContentSourceWords';
import { FetchOutcomeType } from '../src/contracts';

describe('pipeline calendar schedules', () => {
  it('keeps the selected weekdays and local run time through a round trip', () => {
    const calendar = { ...defaultCalendar(), repeat: 'weekly' as const, weekdays: [1, 3, 0], time: '07:05' };
    const cron = calendarCron(calendar);
    expect(cron).toBe('5 7 * * 1,3,0');
    expect(readCalendar(cron)).toEqual(calendar);
    expect(calendarCron({ ...calendar, weekdays: [] })).toBeUndefined();
  });

  it('describes the last day of each month with its date and zone', () => {
    const calendar = { ...defaultCalendar(), repeat: 'monthly' as const, monthDay: 'L' };
    expect(calendarCron(calendar)).toBe('0 9 L * *');
    expect(
      scheduleWords({
        id: 'schedule',
        type: 'postPreviewCapture',
        modeType: 'cron',
        cron: calendarCron(calendar)!,
        timeZone: 'Asia/Tashkent',
        isEnabled: false,
        stage: { batchSize: 3, startsOn: '2026-11-20' },
      }),
    ).toBe('Last day of each month at 09:00 (Asia/Tashkent) · From 2026-11-20 · Off');
    expect(readCalendar('*/15 7-18 * * 1-5')).toBeUndefined();
  });
});

describe('a pipeline turned off after failed runs', () => {
  const autoOff = { atUtc: '2026-11-18T09:30:00Z', runId: 'run', failures: 10, reasonType: FetchOutcomeType.Blocked };

  it('says how many failed runs it took and what the last one ended on', () => {
    expect(autoOffWords(autoOff)).toEqual({
      words: 'Turned off after 10 failed runs',
      detail: `Last run ended blocked · ${clockOf(autoOff.atUtc)}`,
    });
  });

  it('reads a single failure in the singular and an outcome with its underscores as words', () => {
    const words = autoOffWords({ ...autoOff, failures: 1, reasonType: FetchOutcomeType.RateLimited });
    expect(words.words).toBe('Turned off after 1 failed run');
    expect(words.detail).toMatch(/^Last run ended rate limited · /);
  });
});

describe('a stage tuned for fast, small requests', () => {
  const row = { id: 'schedule', timeZone: 'Asia/Tashkent', isEnabled: true, stage: { batchSize: 50 } } as const;

  it('reads a sub-minute interval in seconds and the others as before', () => {
    expect(scheduleWords({ ...row, type: 'postFollowUpCapture', modeType: 'interval', every: 'PT15S' })).toBe(
      'Every 15 s',
    );
    expect(scheduleWords({ ...row, type: 'postFollowUpCapture', modeType: 'interval', every: 'PT45S' })).toBe(
      'Every 45 s',
    );
    expect(scheduleWords({ ...row, type: 'postPreviewCapture', modeType: 'interval', every: 'PT5M' })).toBe(
      'Every 5 min',
    );
    expect(scheduleWords({ ...row, type: 'postPreviewCapture', modeType: 'interval', every: 'PT6H' })).toBe(
      'Every 6 hours',
    );
  });

  it('takes 500 posts per Post FollowUp Capture run, and gives each kind its shortest interval', () => {
    expect(postBatchLimit('postFollowUpCapture')).toBe(500);
    expect(postBatchLimit('postContentProcessing')).toBe(100);
    expect(minimumInterval('postFollowUpCapture')).toBe(15);
    for (const kind of ['capture', 'postPreviewCapture', 'refresh', 'check', 'postContentProcessing'] as const)
      expect(minimumInterval(kind), kind).toBe(300);
  });

  it('names the walk, the gap and the parallel fetches', () => {
    expect(walkWords()).toBe('Resumes its cursor');
    expect(walkWords('resume')).toBe('Resumes its cursor');
    expect(walkWords('full')).toBe('Whole catalog each run');
    expect(walkWords('new')).toBe('Newest pages until a known page');
    expect(gapWords()).toBe('Host pace');
    expect(gapWords(250)).toBe('250 ms apart');
    expect(gapWords(0)).toBe('0 ms apart');
    expect(parallelWords(4)).toBe('4 at once');
  });
});

describe('run durations and triggers', () => {
  it('reads a duration in the shortest unit that fits, and nothing until both ends are known', () => {
    const start = '2026-11-10T08:00:00Z';
    expect(durationWords(start, '2026-11-10T08:00:00.850Z')).toBe('850ms');
    expect(durationWords(start, '2026-11-10T08:00:12.300Z')).toBe('12.3s');
    expect(durationWords(start, '2026-11-10T08:04:12Z')).toBe('4m 12s');
    expect(durationWords(start, '2026-11-10T09:05:00Z')).toBe('1h 5m');
    expect(durationWords(start)).toBeUndefined();
    expect(durationWords(undefined, start)).toBeUndefined();
  });

  it('names what queued a run in words a person reads', () => {
    expect(TriggerWords.manual).toBe('run now');
    expect(TriggerWords.schedule).toBe('schedule');
    expect(TriggerWords.continuation).toBe('previous run');
  });
});
