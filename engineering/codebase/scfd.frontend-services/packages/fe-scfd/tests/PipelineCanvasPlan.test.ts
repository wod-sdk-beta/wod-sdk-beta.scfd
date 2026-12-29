import { describe, expect, it } from 'vitest';
import type {
  PipelineStageModel,
  RunAttemptModel,
  RunOperationModel,
  RunStepModel,
} from '../src/contracts/PipelineStagesModel';
import { pipelineCanvasOf, queueIdOf, type CanvasStage } from '../src/admin/scfdConsole/PipelineCanvasPlan';
import { StageLimits } from './StageLimits';

const Free = { isUnavailable: false, isPaused: false };

const stageOf = (
  type: PipelineStageModel['type'],
  operationKeys: string[],
  rest: Partial<PipelineStageModel> = {},
): PipelineStageModel => ({
  type,
  isAvailable: true,
  options: { batchSize: 1 },
  limits: StageLimits[type],
  runs: [],
  operationKeys,
  ...rest,
});

const operationOf = (key: string, result?: RunOperationModel['result']): RunOperationModel => ({
  key,
  startedAtUtc: '2026-12-29T08:00:00Z',
  ...(result ? { finishedAtUtc: '2026-12-29T08:00:01.200Z', result } : {}),
});

const attemptOf = (operations: RunOperationModel[], isOver: boolean): RunAttemptModel => ({
  workItemId: 'item',
  step: 'fetch',
  target: 'https://source.example/a',
  attempt: 1,
  startedAtUtc: '2026-12-29T08:00:00Z',
  discovered: 0,
  operations,
  ...(isOver ? { finishedAtUtc: '2026-12-29T08:00:02Z' } : {}),
});

const totalOf = (key: string, rest: Partial<RunStepModel> = {}): RunStepModel => ({
  key,
  completed: 0,
  failed: 0,
  skipped: 0,
  running: 0,
  interrupted: 0,
  elapsed: 'PT0S',
  startedAtUtc: '2026-12-29T08:00:00Z',
  ...rest,
});

const preview = stageOf('postPreviewCapture', ['fetch', 'paginate', 'save-discoveries']);
const followUp = stageOf('postFollowUpCapture', ['fetch', 'save-capture'], { pending: 128, failed: 3 });
const processing = stageOf('postContentProcessing', ['load-capture', 'save-result']);
const idle = (stage: PipelineStageModel): CanvasStage => ({ stage, isActive: false });

const statesOf = (entry: CanvasStage) =>
  pipelineCanvasOf([entry], Free).nodes.flatMap((node) => (node.step ? [`${node.id} ${node.state}`] : []));
const edgeInto = (entries: CanvasStage[], from: string) =>
  pipelineCanvasOf(entries, Free).edges.find((edge) => edge.from === from);

describe('pipelineCanvasOf', () => {
  it('draws a lane per stage in stage order, each from its schedule through its steps', () => {
    const flow = pipelineCanvasOf([idle(processing), idle(followUp), idle(preview)], Free);
    expect(flow.lanes.map((lane) => lane.id)).toEqual([preview.type, followUp.type, processing.type]);
    expect(flow.nodes.filter((node) => node.lane === processing.type).map((node) => node.label)).toEqual([
      'On demand',
      'Load saved capture',
      'Save result',
    ]);
  });

  it('draws a queue only from a number the server sent, and a plain connector without one', () => {
    const entries = [idle(preview), idle(followUp), idle(processing)];
    const queues = pipelineCanvasOf(entries, Free).nodes.filter((node) => node.kind === 'store');
    expect(queues.map(({ id, lane, label, detail }) => [id, lane, label, detail])).toEqual([
      [queueIdOf(followUp.type), preview.type, '128 queued', '3 failed'],
    ]);
    expect(edgeInto(entries, 'postFollowUpCapture:save-capture:1')?.to).toBe('postContentProcessing:load-capture:1');
    const uncounted = stageOf(followUp.type, ['fetch']);
    expect(pipelineCanvasOf([idle(preview), idle(uncounted)], Free).nodes.some((node) => node.kind === 'store')).toBe(
      false,
    );
  });

  it('keeps every step where it was planned while a run goes through them', () => {
    const ids = (entry: CanvasStage) => pipelineCanvasOf([entry], Free).nodes.map((node) => node.id);
    const attempt = attemptOf([operationOf('fetch', { status: 'completed' }), operationOf('save-discoveries')], false);
    expect(ids({ stage: preview, isActive: true, attempt })).toEqual(ids(idle(preview)));
    expect(statesOf({ stage: preview, isActive: true, attempt })).toEqual([
      'postPreviewCapture:fetch:1 completed',
      'postPreviewCapture:paginate:1 skipped',
      'postPreviewCapture:save-discoveries:1 running',
    ]);
  });

  it('says what an ended attempt never came to, and stops a step nobody works on any more', () => {
    const failed = attemptOf([operationOf('fetch', { status: 'failed', message: 'No answer.' })], true);
    const nodes = pipelineCanvasOf([{ stage: preview, isActive: false, attempt: failed }], Free).nodes;
    expect(nodes.map((node) => node.detail)).toEqual([undefined, 'No answer.', 'not reached', 'not reached']);
    const left = attemptOf([operationOf('fetch')], false);
    expect(statesOf({ stage: preview, isActive: false, attempt: left })[0]).toBe(
      'postPreviewCapture:fetch:1 interrupted',
    );
  });

  it('does not say a stage that never ran handed something on', () => {
    const attempt = attemptOf([operationOf('load-capture', { status: 'completed' })], true);
    const entries = [idle(followUp), { stage: processing, isActive: false, attempt }];
    expect(edgeInto(entries, 'postFollowUpCapture:save-capture:1')?.state).toBe('waiting');
    expect(edgeInto(entries, 'postContentProcessing:trigger')?.state).toBe('done');
  });

  it('shows figures as a badge and says them in words', () => {
    const attempt = attemptOf([operationOf('fetch', { status: 'completed', input: 40, output: 38 })], true);
    const node = pipelineCanvasOf([{ stage: preview, isActive: false, attempt }], Free).nodes[1];
    expect([node?.badge, node?.badgeLabel]).toEqual(['1.2 s · 40 → 38', '1.2 s, 40 in, 38 out']);
  });

  it.each([
    ['not available', followUp, { isUnavailable: true, isPaused: true }],
    ['pipeline paused', { ...followUp, isAvailable: false }, { isUnavailable: false, isPaused: true }],
    ['disabled', { ...followUp, options: { batchSize: 1, isDisabled: true } }, Free],
  ])('says why a stage does not start by itself: %s', (words, stage, hold) => {
    const flow = pipelineCanvasOf([idle(stage)], hold);
    expect(flow.nodes[0]).toMatchObject({ detail: words, isMuted: true });
    expect(flow.lanes[0]?.isMuted).toBe(true);
  });

  describe('of a whole run', () => {
    const wholeOf = (totals: RunStepModel[], isActive = false, attempts: RunAttemptModel[] = []): CanvasStage => ({
      stage: preview,
      isActive,
      whole: { totals, attempts },
    });
    const nodesOf = (entry: CanvasStage) => pipelineCanvasOf([entry], Free).nodes.filter((node) => node.step);

    it('adds the time up and shows what went in and out of every step', () => {
      const fetch = totalOf('fetch', { completed: 1240, input: 1240, output: 980, elapsed: 'PT4M12S' });
      expect(nodesOf(wholeOf([fetch]))[0]).toMatchObject({
        state: 'completed',
        badge: '4m 12s · 1,240 → 980',
        badgeLabel: '4m 12s, 1,240 in, 980 out',
      });
    });

    it('counts a few failures among many successes and does not call the step failed', () => {
      const [node] = nodesOf(wholeOf([totalOf('fetch', { completed: 1204, failed: 3 })]));
      expect([node!.state, node!.detail]).toEqual(['completed', '3 failed']);
    });

    it('calls a step failed once it failed oftener than not, in the words of the attempt that did', () => {
      const attempt = attemptOf([operationOf('fetch', { status: 'failed', message: 'No answer.' })], true);
      const totals = [totalOf('fetch', { completed: 2, failed: 5 })];
      expect(nodesOf(wholeOf(totals, false, [attempt]))[0]).toMatchObject({ state: 'failed', detail: 'No answer.' });
      expect(nodesOf(wholeOf(totals))[0]).toMatchObject({ state: 'failed', detail: '5 failed' });
    });

    it('says a step is at work from the attempts, whatever its totals say', () => {
      const attempt = attemptOf([operationOf('fetch')], false);
      const totals = [totalOf('fetch', { completed: 1, failed: 9 })];
      expect(statesOf(wholeOf(totals, true, [attempt]))[0]).toBe('postPreviewCapture:fetch:1 running');
      expect(statesOf(wholeOf(totals, false, [attempt]))[0]).toBe('postPreviewCapture:fetch:1 failed');
    });

    it('tells a step the run may still come to from one it passed and one it never reached', () => {
      const saved = totalOf('save-discoveries', { completed: 1 });
      const fetched = totalOf('fetch', { completed: 1 });
      expect(nodesOf(wholeOf([fetched], true)).map((node) => node.state)).toEqual(['completed', 'pending', 'pending']);
      expect(nodesOf(wholeOf([fetched, saved], true)).map((node) => node.state)).toEqual([
        'completed',
        'skipped',
        'completed',
      ]);
      expect(nodesOf(wholeOf([fetched])).map((node) => node.detail)).toEqual([undefined, 'not reached', 'not reached']);
    });

    it('calls a step nobody finished interrupted', () => {
      const cut = totalOf('fetch', { interrupted: 1 });
      expect(statesOf(wholeOf([cut]))[0]).toBe('postPreviewCapture:fetch:1 interrupted');
    });

    it('hands on to the next stage once the last step completed anything', () => {
      const into = (last: RunStepModel) =>
        edgeInto(
          [
            {
              stage: followUp,
              isActive: false,
              whole: { totals: [totalOf('fetch', { completed: 9 }), last], attempts: [] },
            },
            {
              stage: processing,
              isActive: false,
              whole: { totals: [totalOf('load-capture', { completed: 2 })], attempts: [] },
            },
          ],
          'postFollowUpCapture:save-capture:1',
        )?.state;
      expect(into(totalOf('save-capture', { completed: 2, failed: 7 }))).not.toBe('waiting');
      expect(into(totalOf('save-capture', { failed: 9 }))).toBe('waiting');
    });
  });

  it('draws a stage without steps as its schedule alone', () => {
    const flow = pipelineCanvasOf([idle(preview), idle(stageOf(followUp.type, []))], Free);
    expect(flow.nodes.filter((node) => node.lane === followUp.type)).toHaveLength(1);
    expect(flow.edges.some((edge) => edge.to.startsWith(followUp.type))).toBe(false);
  });
});
