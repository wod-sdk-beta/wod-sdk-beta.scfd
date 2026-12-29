import { countEnglish } from '../../../../to-extract/foundation/i18n/PluralForms';

/** Contains the English words of schedules, stage settings and the home page. */
export const EnglishSchedules = {
  /** A stage's schedule in one line. */
  line: {
    onDemand: 'On demand',
    every: (interval: string) => `Every ${interval}`,
    /** An adaptive schedule, from its shortest interval to its longest. */
    everyRange: (shortest: string, longest: string) => `Every ${shortest} to ${longest}`,
    daily: (time: string, zone: string) => `Daily at ${time} (${zone})`,
    weekly: (days: string, time: string, zone: string) => `${days} at ${time} (${zone})`,
    monthly: (day: string, time: string, zone: string) => `Day ${day} of each month at ${time} (${zone})`,
    monthEnd: (time: string, zone: string) => `Last day of each month at ${time} (${zone})`,
    /** A calendar the editor cannot show. */
    custom: (zone: string) => `Custom calendar (${zone})`,
    from: (date: string) => `From ${date}`,
    off: 'Off',
  },
  /** An interval inside a schedule's line. */
  interval: {
    seconds: (count: number) => `${count} s`,
    minutes: (count: number) => `${count} min`,
    hours: (count: number) => countEnglish(count, 'hour'),
    days: (count: number) => countEnglish(count, 'day'),
  },
  /** How often a section is collected or checked, as the settings name a choice. */
  cadence: {
    onDemand: 'on demand',
    weekly: 'weekly',
    daily: 'daily',
    hourly: 'every hour',
    days: (count: number) => `every ${count} days`,
    hours: (count: number) => `every ${count} hours`,
    minutes: (count: number) => `every ${count} minutes`,
  },
  pace: (seconds: number) => `a page every ${seconds} s`,
  /** A source's next collection. */
  next: {
    notScheduled: 'No collection scheduled',
    due: 'Next collection due',
    /** Stands beside `due`; the value is an age. */
    late: (age: string) => `${age} late`,
    in: (span: string) => `Next collection in ${span}`,
    minutes: (count: number) => `${count} min`,
    hours: (count: number) => countEnglish(count, 'hour'),
    days: (count: number) => countEnglish(count, 'day'),
  },
  /** What queued a run. */
  triggers: {
    manual: 'run now',
    schedule: 'schedule',
    continuation: 'previous run',
    join: 'new subscriber',
    intake: 'submission',
    link: 'submitted link',
  },
  /** How a Post Preview Capture stage walks its catalog. */
  walks: {
    full: 'Whole catalog each run',
    new: 'Newest pages until a known page',
    resume: 'Resumes its cursor',
  },
  hostPace: 'Host pace',
  apart: (gapMs: number) => `${gapMs} ms apart`,
  atOnce: (count: number) => `${count} at once`,
  /** A pipeline turned off after failed runs. */
  autoOff: {
    turnedOff: (failures: number) => `Turned off after ${countEnglish(failures, 'failed run')}`,
    ended: 'Last run ended',
    endedWith: (reason: string) => `Last run ended ${reason}`,
  },
  /** The dialog of a stage's settings; `stage` is the stage's name. */
  stage: {
    scheduleFor: (stage: string) => `Schedule for ${stage}`,
    title: (stage: string) => `${stage} schedule`,
    description: 'Choose when this stage runs.',
    schedule: 'Schedule',
    modes: {
      manual: 'On demand',
      interval: 'Fixed interval',
      cron: 'Calendar',
      adaptive: 'Adaptive interval',
      saved: 'Saved calendar',
    },
    everySeconds: 'Every (seconds)',
    everyMinutes: 'Every (minutes)',
    maxSeconds: 'Maximum interval (seconds)',
    maxMinutes: 'Maximum interval (minutes)',
    repeat: 'Repeat',
    repeats: { daily: 'Daily', weekly: 'Weekly', monthly: 'Monthly' },
    runAt: 'Run at',
    weekdays: 'Days of the week',
    monthDay: 'Day of each month',
    lastDay: 'Last day',
    startDate: 'Start date (optional)',
    timeZone: 'Time zone',
    windowTimeZone: 'Time zone for the daily window',
    enable: 'Enable scheduled runs',
    requests: 'Requests',
    walk: 'Walk',
    gap: 'Gap between requests (ms)',
    parallel: 'Parallel fetches',
    pacingNote:
      'An empty gap follows the host pace. A gap of its own replaces the host pace for this stage’s requests; robots delays and refusals still hold the host.',
    processing: 'Processing',
    processor: 'Processor',
    titleContains: 'Title contains',
    publishedSince: 'Published since (UTC)',
    model: 'Model',
    modelRoute: 'Model route',
    localProcessor: 'Local processor',
    promptVersion: 'Prompt version',
    cancel: 'Cancel',
    save: 'Save settings',
    errors: {
      gap: (max: number) => `Enter a whole gap from 0 to ${max} ms, or leave it empty for the host pace.`,
      parallel: (max: number) => `Enter a whole number of parallel fetches from 1 to ${max}.`,
      calendar: 'Choose the calendar days and a time.',
      modelRoute: 'Enter a model route in provider/model format.',
      promptVersion: (max: number) => `Enter a whole prompt version between 1 and ${max}.`,
      notSaved: 'Stage settings could not be saved.',
    },
  },
  home: {
    health: 'Health',
    running: 'Collections running',
    across: (sections: number) => `Across ${countEnglish(sections, 'section')}`,
    failed: 'Failed collections',
    failedNote: 'Failed, interrupted or stopped early, recently; not page or item limits',
    attentionSources: 'Sources needing attention',
    collected: (collected: number, sources: number) => `${collected} of ${countEnglish(sources, 'source')} collected`,
    subscriptions: 'Active subscriptions',
    followingSections: (sections: number) => `Following ${countEnglish(sections, 'section')}`,
    followingSelections: (selections: number) => `Following ${countEnglish(selections, 'selection')}`,
    followingBoth: (sections: number, selections: number) =>
      `Following ${countEnglish(sections, 'section')} and ${countEnglish(selections, 'selection')}`,
    loading: 'Loading…',
    notLoaded: 'Could not load',
    latest: 'Latest collections',
    loadingCollections: 'Loading collections…',
    noCollections: 'No collections yet.',
    needsAttention: 'Needs attention',
    loadingSources: 'Loading sources…',
    noSources: 'Sources appear here once they are registered.',
    availableFine: 'Every available source is fine.',
    allFine: 'Every source is fine.',
    waiting: 'waiting to start',
    readingPaused: 'reading paused',
  },
  /** A source's Overview: its lines that stand alone. */
  overview: {
    NothingNeedsAttention: 'Nothing needs attention',
    WorkerOff: 'The SCFD worker is off on this server · queued runs wait',
    /** The accessible name of the attention rows about the whole source, which carry no heading. */
    WholeContentSource: 'Whole source',
    Checking: 'Checking what needs you…',
    Activity: 'Activity',
    LoadingActivity: 'Loading activity…',
    FewerNewPosts: 'Fewer new posts',
    MoreNewPosts: 'More',
    FailedRun: 'A run failed',
  },
  /** The heading of the Overview's attention panel. */
  attentionPanel: 'Attention',
  /** The Overview's Categories panel: its heading and the lines it shows in place of its tiles. */
  categories: {
    Heading: 'Categories',
    Reading: 'Reading this source’s categories…',
    None: 'This source lists no categories.',
  },
  /** The name a severity glyph reads to a screen reader. */
  severity: { danger: 'Problem', warning: 'Warning' },
  /** One problem of a source in one line; a reason may follow it after `·`. */
  attention: {
    stageFailed: (stage: string) => `${stage} failed`,
    aStageFailed: 'A stage failed',
    backlog: (stage: string) => `${stage} backlog`,
    queued: (count: number) => `${count} queued`,
    failed: (count: number) => `${count} failed`,
    paused: 'Reading is paused',
    refused: 'The site refused a read',
    runs: (count: number) => `${countEnglish(count, 'run')} ${count === 1 ? 'needs' : 'need'} attention`,
  },
  /** Subjects of a failed read. */
  read: {
    subscriptions: 'The subscriptions',
    collections: 'The collections',
    sources: 'The sources',
    attention: 'What needs you',
  },
};

/** The shape every language of these texts has. */
export type SchedulesTexts = typeof EnglishSchedules;
