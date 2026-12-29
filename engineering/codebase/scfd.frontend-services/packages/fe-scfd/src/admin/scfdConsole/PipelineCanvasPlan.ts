import type { RunModel } from '../../contracts/EngineModels';
import {
  PipelineStageKind,
  type PipelineStageModel,
  type RunAttemptModel,
  type RunStepModel,
} from '../../contracts/PipelineStagesModel';
import { formatNumber } from '../../to-extract/foundation/i18n/NumberFormatters';
import {
  FlowEdgeState,
  FlowNodeKind,
  flowEdgeStateOf,
  type FlowEdge,
  type FlowLane,
  type FlowNode,
} from '../../to-extract/presentation/display/flowCanvas';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { clockOf } from './DateWords';
import { modelLabel } from './ModelAnswerWords';
import { OperationState } from './OperationState';
import { inStageOrder, modelOfStage, workLabelOf } from './PipelineActivity';
import { scheduleWords } from './PipelineSchedule';
import {
  CallModel,
  operationElapsed,
  pipelineStepsOf,
  runStepsOf,
  totalElapsed,
  type PipelineStep,
} from './PipelineSteps';

/** One stage with the run its lane shows, whole or by one attempt. */
export interface CanvasStage {
  readonly stage: PipelineStageModel;
  readonly run?: RunModel | undefined;
  readonly isActive: boolean;
  /** The attempt the lane shows; none where it shows the whole run. */
  readonly attempt?: RunAttemptModel | undefined;
  /** The whole run, where the lane shows that. */
  readonly whole?: WholeRunSteps | undefined;
}

/** What a run did as a whole, with the attempts that say why a step failed. */
export interface WholeRunSteps {
  readonly totals: readonly RunStepModel[];
  /** The loaded attempts, newest first. */
  readonly attempts: readonly RunAttemptModel[];
}

/** What holds every stage of the pipeline back. */
export interface CanvasHold {
  /** Whether this host cannot run the source. */
  readonly isUnavailable: boolean;
  readonly isPaused: boolean;
}

/** One node of the canvas, with the stage and the step it stands for. */
export interface PipelineCanvasNode extends FlowNode {
  readonly stage: PipelineStageKind;
  /** The step, when the node is one. */
  readonly step?: PipelineStep;
}

/** What the canvas draws. */
export interface PipelineCanvasFlow {
  readonly lanes: readonly FlowLane[];
  readonly nodes: readonly PipelineCanvasNode[];
  readonly edges: readonly FlowEdge[];
}

/** A step's answer from the source; `HTTP` and the status read the same in every language. */
export const httpAnswerOf = (status: number) => `HTTP ${status}`;

/** The id of the node that starts a stage. */
export const triggerIdOf = (stage: PipelineStageKind) => `${stage}:trigger`;

/** The id of the queue in front of a stage. */
export const queueIdOf = (stage: PipelineStageKind) => `${stage}:queue`;

/** The steps of a stage with the whole run or the attempt's operations over them. @internal */
function stepsOf({ stage, attempt, whole, isActive }: CanvasStage): PipelineStep[] {
  if (whole) return runStepsOf({ operationKeys: stage.operationKeys ?? [], ...whole, isActive });
  const operations = attempt?.operations ?? [];
  const isOver = !isActive || !!attempt?.finishedAtUtc;
  const reached = isOver ? OperationState.Skipped : OperationState.Pending;
  const planned = isActive ? OperationState.Pending : OperationState.Planned;
  const steps = pipelineStepsOf({
    operationKeys: stage.operationKeys ?? [],
    operations,
    unrecorded: operations.length ? reached : planned,
  });
  // An attempt that ended without closing a step does not work on it any more.
  return steps.map((step) =>
    isOver && step.state === OperationState.Running ? { ...step, state: OperationState.Interrupted } : step,
  );
}

/** A count in the reader's own digits, where there is one. @internal */
const countOf = (count?: number) => (count === undefined ? undefined : formatNumber(count, consoleLocale()));

/** How often the whole run carried a step out, by how it ended; nothing stands for a count of none. */
export function stepCounts(total: RunStepModel | undefined, isActive: boolean) {
  const words = consoleTexts().pipelines.canvasRuns.counts;
  const { completed, failed, skipped, interrupted, running } = total ?? {};
  return [
    { id: 'completed', label: words.completed, value: countOf(completed || undefined) },
    { id: 'failed', label: words.failed, value: countOf(failed || undefined) },
    { id: 'skipped', label: words.skipped, value: countOf(skipped || undefined) },
    { id: 'interrupted', label: words.interrupted, value: countOf(interrupted || undefined) },
    { id: 'running', label: words.running, value: isActive ? countOf(running || undefined) : undefined },
  ];
}

/** The figures of a step, in the attempt or the whole run it is shown for; the ones it has. */
export function stepFigures({ operation, total }: PipelineStep) {
  const counts = total ?? operation?.result;
  return {
    elapsed: total ? totalElapsed(total) : operationElapsed(operation),
    input: countOf(counts?.input),
    output: countOf(counts?.output),
  };
}

/** The figures under a step: its duration and what went in and out. @internal */
function badgeOf(step: PipelineStep) {
  const { elapsed, input, output } = stepFigures(step);
  const words = consoleTexts().pipelines.canvas;
  const one = input ? words.countIn(input) : output ? words.countOut(output) : '';
  const both = input && output ? { input, output } : undefined;
  const badge = [elapsed, both ? `${both.input} → ${both.output}` : one].filter(Boolean).join(' · ');
  if (!badge) return {};
  const spoken = both ? words.spokenCounts(both.input, both.output) : one;
  return { badge, badgeLabel: [elapsed, spoken].filter(Boolean).join(', ') };
}

/** The one line under a step's name: why or how often it failed, its answer, or its model. @internal */
function stepDetail(step: PipelineStep, stage: PipelineStageModel, isOver: boolean) {
  const result = step.operation?.result;
  const failure = step.failure ?? result?.message;
  if (step.state === OperationState.Failed && failure) return failure;
  if (step.total?.failed) return consoleTexts().pipelines.failed(step.total.failed);
  if (!step.operation && !step.total && step.state === OperationState.Skipped && isOver) {
    return consoleTexts().pipelines.canvas.notReached;
  }
  if (result?.httpStatus) return httpAnswerOf(result.httpStatus);
  const model = step.key === CallModel ? modelOfStage(stage) : undefined;
  return model ? modelLabel(model) : undefined;
}

/** What starts a stage: its cadence, and when it is due or why it is not. @internal */
function triggerOf(stage: PipelineStageModel, hold: CanvasHold): PipelineCanvasNode {
  const { schedule } = stage;
  const words = consoleTexts().pipelines;
  const held =
    hold.isUnavailable || !(stage.isAvailable || hold.isPaused)
      ? words.canvas.notAvailable
      : hold.isPaused
        ? words.canvas.pipelinePaused
        : stage.options.isDisabled
          ? words.disabled
          : undefined;
  const due = schedule?.isEnabled && schedule.nextDueAtUtc ? clockOf(schedule.nextDueAtUtc) : undefined;
  const detail = held ?? (due ? words.canvas.nextDue(due) : undefined);
  return {
    id: triggerIdOf(stage.type),
    lane: stage.type,
    stage: stage.type,
    kind: FlowNodeKind.Trigger,
    label: scheduleWords(schedule),
    ...(detail ? { detail } : {}),
    isMuted: !!held || schedule?.isEnabled === false,
  };
}

/** The connector between two lanes: a stage that never got to its end has handed nothing on. @internal */
function handOverState(from: PipelineCanvasNode, to: PipelineCanvasNode) {
  const hasHandedOn =
    from.kind === FlowNodeKind.Store || from.state === OperationState.Completed || !!from.step?.total?.completed;
  return hasHandedOn ? flowEdgeStateOf(from.state, to.state) : FlowEdgeState.Waiting;
}

/** Lays the stages out as lanes: what starts each, its steps, and what one hands to the next. */
export function pipelineCanvasOf(entries: readonly CanvasStage[], hold: CanvasHold): PipelineCanvasFlow {
  const stages = inStageOrder(entries.map(({ stage }) => stage));
  const lanes: FlowLane[] = [];
  const nodes: PipelineCanvasNode[] = [];
  const edges: FlowEdge[] = [];
  /** What the lane above hands on: its queue, or its last step. */
  let handingOver: PipelineCanvasNode | undefined;

  for (const [index, stage] of stages.entries()) {
    const entry = entries.find((row) => row.stage === stage)!;
    const isOver = !entry.isActive || !!entry.attempt?.finishedAtUtc;
    const trigger = triggerOf(stage, hold);
    const steps = stepsOf(entry).map((step): PipelineCanvasNode => {
      const detail = stepDetail(step, stage, isOver);
      return {
        id: `${stage.type}:${step.id}`,
        lane: stage.type,
        stage: stage.type,
        kind: FlowNodeKind.Step,
        label: step.label,
        state: step.state,
        step,
        ...(detail ? { detail } : {}),
        ...badgeOf(step),
      };
    });
    const row = [trigger, ...steps];
    lanes.push({ id: stage.type, label: workLabelOf(stage.type), isMuted: !!trigger.isMuted && !entry.isActive });
    nodes.push(...row);
    for (const [at, node] of row.slice(1).entries()) {
      edges.push({ from: row[at]!.id, to: node.id, state: flowEdgeStateOf(row[at]!.state, node.state) });
    }

    const first = steps[0];
    if (handingOver && first) {
      edges.push({ from: handingOver.id, to: first.id, state: handOverState(handingOver, first) });
    }
    const last = steps.at(-1);
    const next = stages[index + 1];
    // Only Follow-up Capture comes with the size of its queue; a hand-over without one is a plain connector.
    const queue = next?.type === PipelineStageKind.PostFollowUpCapture ? queueOf(next, stage.type) : undefined;
    if (queue) nodes.push(queue);
    if (queue && last) edges.push({ from: last.id, to: queue.id, state: flowEdgeStateOf(last.state) });
    handingOver = queue ?? last;
  }
  return { lanes, nodes, edges };
}

/** What waits in front of a stage, drawn at the end of the lane that filled it. @internal */
function queueOf(stage: PipelineStageModel, lane: PipelineStageKind): PipelineCanvasNode | undefined {
  // The server leaves the figure out where nothing is counted.
  if (stage.pending === undefined || stage.pending === null) return undefined;
  const { queued, failed } = consoleTexts().pipelines;
  return {
    id: queueIdOf(stage.type),
    lane,
    stage: stage.type,
    kind: FlowNodeKind.Store,
    label: queued(stage.pending),
    ...(stage.failed ? { detail: failed(stage.failed) } : {}),
  };
}
