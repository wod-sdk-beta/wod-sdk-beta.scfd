import { describe, expect, it } from 'vitest';
import type { RunModel } from '@wod-sdk-beta/fe-scfd/contracts';
import { demoAttemptsOf, demoOperationKeys, DemoStepMs, demoStepsOf } from '../src/integration/demo/DemoRunSteps';
import { sayInEnglish } from './DemoClient';

const Keys = demoOperationKeys('postPreviewCapture', false);
const Start = Date.parse('2026-12-29T08:00:00Z');

const runOf = (change: Partial<RunModel>) =>
  ({
    id: 'run-1',
    type: 'postPreviewCapture',
    status: 'running',
    startedAtUtc: new Date(Start).toISOString(),
    pages: 0,
    captured: 0,
    unchanged: 0,
    failed: 0,
    ...change,
  }) as RunModel;

describe('demoAttemptsOf', () => {
  it('goes through the steps of a run at work, then on to the next item', () => {
    const at = (steps: number) => demoAttemptsOf(sayInEnglish, runOf({}), Keys, Start + steps * DemoStepMs + 1);
    expect(at(1)[0]?.operations?.map((step) => step.result?.status)).toEqual(['completed', undefined]);
    expect(at(1)[0]?.finishedAtUtc).toBeUndefined();
    expect(at(Keys.length)).toHaveLength(2);
    expect(at(Keys.length)[1]?.finishedAtUtc).toBeDefined();
  });

  it('ends a failed run at the step that did not get through, with the run’s own message', () => {
    const run = runOf({ status: 'failed', failed: 1, message: 'No answer.', finishedAtUtc: '2026-12-29T08:00:10Z' });
    const [attempt] = demoAttemptsOf(sayInEnglish, run, Keys, Start);
    expect(attempt?.operations?.map((step) => step.result?.status)).toEqual(['completed', 'failed']);
    expect(attempt?.message).toBe('No answer.');
  });

  it('fails the last attempts of a run that ended with some failures', () => {
    const run = runOf({ status: 'partial', pages: 5, failed: 2, finishedAtUtc: '2026-12-29T08:01:00Z' });
    const outcomes = demoAttemptsOf(sayInEnglish, run, Keys, Start).map((attempt) => attempt.outcomeType);
    expect(outcomes).toEqual(['httpError', 'httpError', 'ok', 'ok', 'ok']);
    const [, parsed] = demoStepsOf(demoAttemptsOf(sayInEnglish, run, Keys, Start));
    expect(parsed).toMatchObject({ key: 'parse-response', completed: 3, failed: 2 });
  });

  it('keeps the steps a stopped run had come to, and moves no further', () => {
    const run = runOf({ status: 'cancelled', finishedAtUtc: new Date(Start + DemoStepMs * 1.5).toISOString() });
    const [attempt, ...others] = demoAttemptsOf(sayInEnglish, run, Keys, Start + 60_000);
    expect(others).toEqual([]);
    expect(attempt).toMatchObject({ outcomeType: 'cancelled', finishedAtUtc: run.finishedAtUtc });
    expect(attempt?.operations?.map((step) => step.result?.status)).toEqual(['completed', undefined]);
    expect(demoStepsOf([attempt!])[1]).toMatchObject({ completed: 0, running: 0, interrupted: 1 });
  });

  it('has no attempts for a queued run', () => {
    const queued = { ...runOf({ status: 'queued' }), startedAtUtc: undefined } as unknown as RunModel;
    expect(demoAttemptsOf(sayInEnglish, queued, Keys, Start)).toEqual([]);
  });
});

describe('demoStepsOf', () => {
  it('sums each step over every attempt, in the order the steps first started', () => {
    const steps = demoStepsOf(demoAttemptsOf(sayInEnglish, runOf({}), Keys, Start + Keys.length * DemoStepMs + 1));
    expect(steps.map((step) => step.key)).toEqual(Keys);
    expect(steps[0]).toMatchObject({ completed: 1, running: 1, output: 1, elapsed: 'PT0.9S' });
    expect(steps[0]?.finishedAtUtc).toBeUndefined();
    expect(steps[1]).toMatchObject({ completed: 1, running: 0, input: 1, output: 24 });
    expect(steps[1]?.finishedAtUtc).toBeDefined();
  });
});
