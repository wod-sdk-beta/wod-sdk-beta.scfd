import { countEnglish } from '../../../../to-extract/foundation/i18n/PluralForms';

/** What a site's answer came to, shared by a run's problem and an attempt's outcome. @internal */
const outcomes = {
  ok: 'ok',
  gone: 'gone',
  robotsDisallowed: 'robots disallowed',
  restricted: 'restricted',
  challenge: 'bot check',
  waitingRoom: 'waiting room',
  blocked: 'blocked',
  rateLimited: 'rate limited',
  renderRequired: 'render required',
  networkError: 'network error',
  fetchTimeout: 'timed out',
  httpError: 'site error',
  unexpectedContent: 'unexpected content',
  responseTooLarge: 'response too large',
  invalidRedirect: 'invalid redirect',
  unrecognized: 'unrecognized',
  notApproved: 'not approved',
  providerFailed: 'provider failed',
  quotaExhausted: 'quota exhausted',
  budgetExceeded: 'budget exceeded',
  capabilityUnavailable: 'capability unavailable',
  loginRequired: 'login required',
  decodeError: 'decode error',
};

/** Contains the English words of runs: their statuses, stop reasons, failures, facts and audit. */
export const EnglishRuns = {
  /** The kinds of work a run does, by their full names. */
  work: {
    postPreviewCapture: 'Post Preview Capture',
    postFollowUpCapture: 'Post FollowUp Capture',
    postContentProcessing: 'Post Content Processing',
    capture: 'Full collection',
    refresh: 'Refresh',
    sweep: 'Sweep',
    check: 'Check',
    metrics: 'Metrics',
    link: 'Link',
    intake: 'Intake',
  },
  /** A full collection in a sentence: `Open collection run audit`. */
  collection: 'collection',
  /** A stage where there is no room for its name. */
  workShort: {
    postPreviewCapture: 'PPC',
    postFollowUpCapture: 'PFC',
    postContentProcessing: 'PCP',
  },
  /** A run by its status. */
  statuses: {
    queued: 'queued',
    running: 'running',
    completed: 'completed',
    partial: 'partial',
    failed: 'failed',
    cancelled: 'cancelled',
    interrupted: 'interrupted',
    paused: 'paused',
  },
  /** Why a run stopped. */
  reasons: {
    exhausted: 'exhausted',
    noItems: 'no items',
    pageLimit: 'page limit',
    itemLimit: 'item limit',
    requestLimit: 'request limit',
    byteLimit: 'byte limit',
    timeLimit: 'time limit',
    repeatedPage: 'repeated page',
    repeatedItems: 'repeated items',
    detailFailures: 'detail failures',
    budgetHard: 'budget hard',
    quotaExhausted: 'quota exhausted',
    windowClosed: 'window closed',
    cancelled: 'cancelled',
    interrupted: 'interrupted',
    leaseExpired: 'lease expired',
    executionFailed: 'execution failed',
    sourceOutcome: 'source outcome',
  },
  /** What a site's answer came to. */
  outcomes,
  /** The page limit a run stopped at. */
  pageLimitOf: (pages: number) => `${pages}-page limit`,
  /** What a run did, one fact each. */
  counts: {
    found: (count: number) => `${count} found`,
    added: (count: number) => `${count} new`,
    addedOfFound: (added: number, found: number) => `${added} new of ${found} found`,
    updated: (count: number) => `${count} updated`,
    processed: (count: number) => `${count} processed`,
    captured: (count: number) => `${count} captured`,
    unchanged: (count: number) => `${count} unchanged`,
    failed: (count: number) => `${count} failed`,
  },
  /** The labels of a run's figures, shared by its facts, its attempts and their steps. */
  figures: {
    duration: 'Duration',
    trigger: 'Trigger',
    result: 'Result',
    requests: 'Requests',
    step: 'Step',
    response: 'Response',
    found: 'Found',
    retryAfter: 'Retry after',
    model: 'Model',
    input: 'Input',
    output: 'Output',
  },
  /** When a run started or was queued, and the link of that time to the run. */
  facts: {
    ran: 'Ran',
    queued: 'Queued',
    openRan: (at: string) => `Open the run · ran ${at}`,
    openQueued: (at: string) => `Open the run · queued ${at}`,
  },
  /** The Runs tab of a source. */
  tab: {
    all: 'All',
    needsAttention: 'Needs attention',
    filter: 'Filter runs',
    showEveryDay: (day: string) => `Show every day, not only ${day}`,
    refresh: 'Refresh runs',
    table: 'Runs',
    when: 'When',
    section: 'Section',
    result: 'Result',
    found: 'What it found',
    /** `kind` is the work of the run, in lower case. */
    openAudit: (kind: string) => `Open ${kind} run audit`,
    paused: 'paused',
    pausedUntil: (until: string) => `paused until ${until}`,
    waitingToStart: 'waiting to start',
    reading: 'reading the source',
    waitingForProvider: 'waiting for the provider',
    newRuns: (count: number) => countEnglish(count, 'new run'),
    older: 'Show older runs',
    olderLoaded: (added: number, loaded: number, total?: number) =>
      total === undefined ? `${added} older runs loaded` : `${added} older runs loaded, ${loaded} of ${total}`,
    allLoaded: (loaded: number) => `All ${loaded} runs loaded`,
    noMatch: 'No run matches',
    none: 'No collections yet',
    noneDescription: 'They appear here as soon as one is queued.',
    unavailable: 'Could not load runs',
    notLoaded: 'Could not load runs.',
    olderNotLoaded: 'Could not load older runs.',
  },
  /** The pill of a source's last collection, and the lines of its hint. */
  pill: {
    openAudit: (pill: string) => `${pill}. Open run audit`,
    notCollected: 'This source has not been collected yet',
    lastCollection: 'Last collection',
  },
  /** What a source's header says of its newest runs, one line each. */
  lastCollection: {
    queued: 'Collection queued',
    queuedAt: (when: string) => `queued ${when}`,
    paused: 'Collection paused',
    resumes: 'It resumes when the provider allows more reads',
    collecting: 'Collecting now',
    successful: 'Last successful collection',
    latestRun: (when: string) => `Latest run ${when}`,
  },
  /** What the console says of the runs it starts, stops and watches. */
  actions: {
    queued: 'Collection queued.',
    sourceRunsQueued: (count: number) => (count === 1 ? 'Source run queued.' : `${count} source runs queued.`),
    stopped: 'Collection stopped.',
    failed: (source: string) => `${source} collection failed`,
  },
  /** One run's audit: its attempts and their operations. */
  audit: {
    runsOf: (source: string) => `Runs of ${source}`,
    /** The subjects of a failed read. */
    read: { audit: 'The run audit', details: 'Some run details' },
    loading: 'Loading run…',
    notFound: 'Run not found',
    notFoundNote: 'This run is not among the runs you can see.',
    title: (work: string) => `${work} run`,
    stepTotals: 'Step totals',
    stepAttempts: 'Step attempts',
    waiting: 'Waiting for the worker.',
    noneOnPage: 'No recorded attempts on this page.',
    finalAttempt: (attempt: number) => `final attempt ${attempt}`,
    inspect: 'Inspect steps',
    inspectAttempt: (attempt: number) => `Inspect the steps of attempt ${attempt}`,
    started: 'Started',
    previousAttempts: (count: number) => `Previous attempts · ${count}`,
    previousPage: 'Previous',
    nextPage: 'Next',
    canvas: 'Pipeline canvas',
    operations: 'Attempt operations',
    plannedSteps: 'Planned steps',
    pipelineSteps: 'Pipeline steps',
    attemptTarget: 'Attempt target',
    attempt: (target: string, attempt: number, outcome: string) => `${target} · attempt ${attempt} · ${outcome}`,
    retryAt: (at: string) => `Retry after ${at}`,
    outcomeOnly: 'This attempt has an outcome record.',
    waitingForPlan: 'Waiting for the pipeline plan.',
    newer: 'Newer attempts',
    older: 'Older attempts',
  },
  /** The attempts of a run as the audit and the canvas name them. */
  attempts: {
    /** An attempt that has no outcome yet. */
    running: 'Running',
    /** By the outcome's code, in the code's own words. */
    outcomes: {
      ...outcomes,
      challenge: 'challenge',
      fetchTimeout: 'fetch timeout',
      httpError: 'http error',
      interrupted: 'interrupted',
      cancelled: 'cancelled',
    },
    page: (page: string, host: string) => `Page ${page} · ${host}`,
    followLatest: 'Follow latest attempt',
  },
  /** The step an attempt ran, by its key. */
  steps: { enumerate: 'enumerate', detail: 'detail', check: 'check', listings: 'listings', process: 'process' },
  /** The steps of one attempt, drawn with the details of the chosen one. */
  stepDetails: 'Step details',
};

/** The shape every language of these texts has. */
export type RunsTexts = typeof EnglishRuns;
