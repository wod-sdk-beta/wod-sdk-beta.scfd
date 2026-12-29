import type { PipelineStageKind, PipelineStageLimits } from '../src/contracts/PipelineStagesModel';

const shared = {
  minIntervalSeconds: 300,
  maxGapMs: 60000,
  maxParallel: 16,
  maxTitleFilterLength: 200,
  maxModelLength: 100,
};

/** The limits the server publishes with each stage. */
export const StageLimits: Readonly<Record<PipelineStageKind, PipelineStageLimits>> = {
  postPreviewCapture: shared,
  postFollowUpCapture: { ...shared, maxBatchSize: 500, minIntervalSeconds: 15 },
  postContentProcessing: { ...shared, maxBatchSize: 2000 },
};
