/** Defines the console's route names. */
export const RouteName = {
  /** Refers to the console route. */
  Console: 'console',
  /** Refers to the home route. */
  Home: 'home',
  /** Refers to the sources route. */
  Sources: 'sources',
  /** Refers to the available route. */
  Available: 'available',
  /** Refers to the source route. */
  Source: 'source',
  /** Refers to the source posts route. */
  ContentSourcePosts: 'source-posts',
  /** Refers to the source processed route. */
  ContentSourceProcessed: 'source-processed',
  /** Refers to the source processed post route. */
  ContentSourceProcessedPost: 'source-processed-post',
  /** Refers to the source post route. */
  ContentSourcePost: 'source-post',
  /** Refers to the source runs route. */
  ContentSourceRuns: 'source-runs',
  /** Refers to the source pipelines route. */
  ContentSourcePipelines: 'source-pipelines',
  /** Refers to the source run route. */
  ContentSourceRun: 'source-run',
  /** Refers to the source settings route. */
  ContentSourceSettings: 'source-settings',
  /** Refers to the pipelines route. */
  Pipelines: 'pipelines',
  /** Refers to the pipeline route. */
  Pipeline: 'pipeline',
  /** Refers to the pipeline canvas route. */
  PipelineCanvas: 'pipeline-canvas',
  /** Refers to the pipeline overview route. */
  PipelineOverview: 'pipeline-overview',
  /** Refers to the pipeline logs route. */
  PipelineLogs: 'pipeline-logs',
  /** Refers to the pipeline discoveries route. */
  PipelineDiscoveries: 'pipeline-discoveries',
  /** Refers to the pipeline run route. */
  PipelineRun: 'pipeline-run',
  /** Refers to the pipeline stage route. */
  PipelineStage: 'pipeline-stage',
  /** Refers to the pipeline stage canvas route. */
  PipelineStageCanvas: 'pipeline-stage-canvas',
  /** Refers to the pipeline stage overview route. */
  PipelineStageOverview: 'pipeline-stage-overview',
  /** Refers to the pipeline stage logs route. */
  PipelineStageLogs: 'pipeline-stage-logs',
  /** Refers to the pipeline stage discoveries route. */
  PipelineStageDiscoveries: 'pipeline-stage-discoveries',
  /** Refers to the pipeline stage run route. */
  PipelineStageRun: 'pipeline-stage-run',
  /** Refers to the route of a run named alone. */
  Run: 'run',
  /** Refers to the subjects route. */
  Subjects: 'subjects',
  /** Refers to the subject route. */
  Subject: 'subject',
  /** Refers to the subscribers route. */
  Subscribers: 'subscribers',
  /** Refers to the access route. */
  Access: 'access',
  /** Refers to the media route. */
  Media: 'media',
} as const;

export type RouteName = (typeof RouteName)[keyof typeof RouteName];
