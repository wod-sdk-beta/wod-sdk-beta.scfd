import { formatNumber } from '../../../../to-extract/foundation/i18n/NumberFormatters';
import { UiLanguageNames } from '../../../../to-extract/foundation/i18n/UiLanguage';

/** A stage's name inside an English sentence; a template, since the texts' test renders a value as a number. @internal */
const lower = (stage: string) => `${stage}`.toLowerCase();

/** Contains the English words of the pipelines, their stages and discoveries. */
export const EnglishPipelines = {
  title: 'Pipelines',
  one: 'Pipeline',
  noAccess: 'This session cannot read pipelines.',
  loading: 'Loading pipelines…',
  loadingRuns: 'Loading runs…',
  /** The link after a turned-off pipeline's last run. */
  theRun: 'the run',
  /** When a schedule starts its stage again; `time` is a time of day, with its date on another day. */
  next: (time: string) => `next ${time}`,
  disabled: 'disabled',
  queued: (count: number) => `${count} queued`,
  failed: (count: number) => `${formatNumber(count, UiLanguageNames.en.tag)} failed`,
  /** Subjects of a failed read. */
  read: {
    pipelines: 'The pipelines',
    runs: 'The runs',
    stages: 'The stages',
    stepDetails: 'Some step details',
    discoveries: 'Discoveries',
  },
  /** A pipeline by its status. */
  statuses: { proposed: 'proposed', active: 'active', paused: 'paused', archived: 'archived' },
  /** The list of every section's pipelines. */
  list: {
    searchPlaceholder: 'Search sources and sections',
    search: 'Search pipelines',
    filter: 'Filter sections',
    all: 'All',
    inFlight: 'In flight',
    needsAttention: 'Needs attention',
    none: 'This workspace has no registered pipelines.',
    noMatch: 'No pipelines match these filters.',
    sectionColumn: 'Section and pipelines',
    lastRunColumn: 'Last run',
    nextRunColumn: 'Next run',
    openStage: (stage: string, section: string) => `Open ${stage} pipeline for ${section}`,
    /** The same, with its last run: `status` in words and `ago`, how long ago it last moved. */
    openStageRan: (stage: string, section: string, status: string, ago: string) =>
      `Open ${stage} pipeline for ${section}: ${status} ${ago}`,
    openTurnedOffRun: (section: string) => `Open the run that turned ${section} off`,
    noRuns: 'No runs yet',
    idle: 'Nothing in flight',
  },
  /** One pipeline's page. */
  page: {
    notFound: 'This pipeline was not found in the open workspace.',
    loading: 'Loading pipeline…',
    unavailable: 'This pipeline is unavailable.',
    stagePipeline: (stage: string) => `${stage} pipeline`,
    openTurnedOffRun: 'Open the run that turned the schedules off',
    pause: 'Pause pipeline',
    resume: 'Resume pipeline',
    views: 'Pipeline views',
    tabs: { canvas: 'Canvas', overview: 'Overview', logs: 'Logs', discoveries: 'Discoveries' },
    sourceUnavailable: 'Source details are unavailable.',
    stage: 'Stage',
    sectionPipelines: 'Section pipelines',
    runMonitor: 'Run monitor',
    selectedRun: 'Selected run',
    currentRun: 'Current run',
    latestRun: 'Latest run',
    followLive: 'Follow live',
    followingLive: 'following live',
    runHistory: 'Run history',
    stale: 'stale',
    filterByStage: 'Filter history by stage',
    allStages: 'All stages',
    /** A full collection of an Instagram pipeline. */
    capture: 'Capture',
    runsNotLoaded: 'No run could be loaded.',
    noRuns: 'No runs yet.',
    noRunsForPipeline: 'No runs for this pipeline yet.',
    noMatchingRuns: 'No matching runs.',
  },
  /** One stage's card. */
  card: {
    notUpdated: 'Stage could not be updated.',
    notQueued: 'The stage could not be queued.',
    openStage: (stage: string) => `Open ${stage} pipeline`,
    noRuns: 'No runs yet.',
    batchSize: (stage: string) => `Batch size for ${stage}`,
    /** The unit after the field that holds the batch size; `count` is the number in the field. */
    postsPerRun: (() => 'posts per run') as (count: number) => string,
    postsPerRunOf: (count: number) => `${count} posts per run`,
    batchHint: (limit: number) => `1–${limit} posts per run. Press Enter to save.`,
    apply: 'Apply',
    noCatalog: 'This section has no published discovery catalog.',
    unavailable: 'This stage is unavailable.',
    disableStage: (stage: string) => `Disable ${lower(stage)} stage`,
    enableStage: (stage: string) => `Enable ${lower(stage)} stage`,
    disable: 'Disable',
    enable: 'Enable',
    runStage: (stage: string) => `Run ${lower(stage)} now`,
    runNow: 'Run now',
  },
  /** What a section's pipeline discovered. */
  discoveries: {
    title: 'Discoveries',
    status: 'Status',
    notLoaded: 'Discoveries could not be loaded.',
    loading: 'Loading discoveries…',
    none: 'No discoveries on this page.',
    post: 'Post',
    catalog: 'Catalog',
    lastSeen: 'Last seen',
    untitled: 'Untitled post',
    published: 'published',
    page: 'Page',
    /** The choices of the status filter. */
    all: 'All',
    choices: { pending: 'Pending', captured: 'Captured', failed: 'Failed', gone: 'Gone' },
    /** A discovery by its status, as its pill says it. */
    pills: { pending: 'pending', captured: 'captured', failed: 'failed', gone: 'gone' },
    nextCapture: (time: string) => `next capture ${time}`,
    previous: 'Previous',
    next: 'Next',
  },
  /** The run control in a source's header. */
  headerRun: {
    stop: 'Stop the collection',
    collectNow: 'Collect now',
    sourceUnavailable: 'This source is currently unavailable for collecting.',
    loadingSections: 'Loading the sections…',
    noSection: 'Configure a section in Settings before collecting.',
    sectionsNotLoaded: 'The sections could not be loaded.',
    allPaused: 'Enable a section to run a collection.',
    noAction: 'Configure a collection action for a section before running it.',
    stopRefused: 'The collection could not stop. Press to try again.',
    pressAgain: 'Press to try again.',
    startRefused: 'The collection could not start. Press to try again.',
    runConfigured: 'Run the configured collection now',
    notStopped: "Couldn't stop the collection",
    /** A refused start, with the server's reason when it gave one. */
    notStarted: (reason: string) =>
      reason ? `Couldn't start the collection. ${reason}` : "Couldn't start the collection",
  },
  /** When a source runs next. */
  nextRun: {
    automatic: 'Automatic runs enabled',
    none: 'No runs scheduled',
    stage: (stage: string) => `Next ${lower(stage)} run`,
    collection: 'Next collection',
  },
  /** What a change to a pipeline says, and the names of a section without one. */
  store: {
    unread: 'The pipelines could not be read since a stage changed. Try again once they load.',
    wholeSource: 'Whole source',
    section: 'Section',
    turnedOn: 'Section turned on.',
    saved: 'Section saved.',
    profileSaved: 'Profile saved. No collection is scheduled.',
    updated: 'Section updated.',
    collected: (section: string) => `${section} is collected.`,
    notCollected: (section: string) => `${section} is no longer collected.`,
    sectionSaved: (section: string) => `${section} saved.`,
  },
  /** How long one step took. */
  elapsed: {
    milliseconds: (count: number) => `${count} ms`,
    seconds: (count: number) => `${count.toFixed(1)} s`,
  },
  /** The canvas of a pipeline's stages and steps. */
  canvas: {
    /** A step by its key. */
    steps: {
      'prepare-authentication': 'Prepare authentication',
      fetch: 'Fetch source',
      'parse-response': 'Parse source response',
      'deserialize-response': 'Deserialize source response',
      'inspect-link': 'Check link availability',
      paginate: 'Find continuation pages',
      'save-discoveries': 'Save discoveries',
      'normalize-capture': 'Normalize capture',
      'save-capture': 'Save capture',
      'resolve-model': 'Resolve model',
      'load-capture': 'Load saved capture',
      'deserialize-capture': 'Deserialize capture',
      'process-capture': 'Process capture',
      'call-model': 'Call model',
      'deserialize-result': 'Deserialize model result',
      'save-result': 'Save result',
    },
    /** A step by its state. */
    states: {
      planned: 'planned',
      pending: 'pending',
      running: 'running',
      completed: 'completed',
      failed: 'failed',
      skipped: 'skipped',
      interrupted: 'interrupted',
    },
    /** The accessible names of a pipeline's canvas and of one stage's. */
    pipelineSteps: (pipeline: string) => `Steps of the pipeline ${pipeline}`,
    stageSteps: (stage: string) => `Steps of ${stage}`,
    /** The words of the generic flow canvas. */
    flow: {
      canvas: 'canvas',
      hint: 'Arrow keys move between the steps, Enter opens one, Escape closes it.',
      controls: 'Zoom',
      zoomIn: 'Zoom in',
      zoomOut: 'Zoom out',
      reset: 'reset zoom',
      fit: 'Show everything',
      /** One step of a spoken change of state. */
      stateOf: (step: string, state: string) => `${step} ${state}`,
    },
    /** What a phone held upright sees. */
    gate: {
      title: 'Turn your phone',
      description: 'The canvas shows a pipeline from left to right, so it needs the wide side of the screen.',
      turn: 'Turn the screen for me',
      refused: 'The browser did not turn the screen. Switch the rotation lock off and turn the phone.',
    },
    gateAlternative: 'Open the overview instead',
    /** Why a stage does not start by itself, under its schedule. */
    pipelinePaused: 'pipeline paused',
    notAvailable: 'not available',
    /** The same moment under a schedule's node, which holds one short line; `time` may carry a date. */
    nextDue: (time: string) => `next ${time}`,
    /** A step the finished attempt never came to. */
    notReached: 'not reached',
    /** The items a step took in and gave on, as a screen reader says them. */
    spokenCounts: (input: string, output: string) => `${input} in, ${output} out`,
    /** One of the two counts alone, under a step and spoken. */
    countIn: (count: string) => `${count} in`,
    countOut: (count: string) => `${count} out`,
    /** A lane's head. */
    noRuns: 'no runs yet',
    noSteps: 'this source has no steps for this stage',
    openStage: (stage: string) => `Open ${stage}`,
    stageSettings: (stage: string) => `Settings of ${stage}`,
    loading: 'Loading the canvas…',
    noStages: 'This pipeline has no stages to draw.',
    /** The attempt picker over a stage's canvas. */
    attempt: 'Attempt',
    newerAttempts: 'Newer attempts',
    olderAttempts: 'Older attempts',
    /** The details beside the canvas. */
    details: {
      step: 'Step details',
      stage: 'Stage',
      queue: 'Queue',
      close: 'Close the details',
      started: 'Started',
      duration: 'Duration',
      input: 'In',
      output: 'Out',
      response: 'Response',
      model: 'Model',
      attempt: 'Attempt',
      target: 'Target',
      openLogs: 'Open the run in Logs',
      openDiscoveries: 'Open discoveries',
      waiting: 'Waiting',
      failed: 'Failed',
      queueNote: 'Posts Preview Capture found that wait for Follow-up Capture to read their details.',
      plannedNote: 'No run has reached this step yet.',
      unknownNote: 'The latest run has no recorded steps to show.',
      pendingNote: 'The running attempt has not reached this step yet.',
      notReachedNote: 'The attempt ended before this step.',
    },
  },
  /** The runs of a canvas: which one it shows, and what a step did over the whole of it. */
  canvasRuns: {
    /** The accessible names of the run pickers. */
    run: 'Run',
    runOf: (stage: string) => `Run of ${stage}`,
    followLatest: 'Follow the latest run',
    /** The choice of the attempt picker that shows every attempt together. */
    wholeRun: 'Whole run',
    /** The link of a run's log to its canvas. */
    showOnCanvas: 'Show on the canvas',
    /** Subject of a failed read: a run the address of the canvas names. */
    linked: 'The linked run',
    /** How often a step was carried out, by how it ended. */
    counts: {
      completed: 'Completed',
      failed: 'Failed',
      skipped: 'Skipped',
      interrupted: 'Interrupted',
      running: 'Running',
    },
    finished: 'Finished',
    totalTime: 'Total time',
    lastFailure: (message: string) => `Last failure: ${message}`,
    pendingNote: 'The run has not reached this step yet.',
    notReachedNote: 'The run ended before this step.',
  },
  /** Stopping a stage's run, and the question before it. */
  stop: {
    stop: 'Stop',
    stopStage: (stage: string) => `Stop the run of ${stage}`,
    ask: (stage: string) => `Stop the run of ${stage}?`,
    effect: 'The run ends at once and keeps what it has saved. The stage can be run again at any time.',
    keepRunning: 'Keep running',
    failed: 'The run could not be stopped',
  },
};

/** The shape every language of these texts has. */
export type PipelinesTexts = typeof EnglishPipelines;
