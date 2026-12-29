/** Contains the English words of a source's settings and pipelines tabs. */
export const EnglishSettings = {
  /** Subjects of a failed read. */
  read: {
    listedSections: 'The sections this source’s reader lists',
    sectionSettings: 'The sections’ settings',
    captureSettings: 'The capture settings',
    profiles: 'The profiles',
    stages: 'The stages',
  },
  /** The first card of Settings, by what the source's reader lists: one publisher, profiles to add, or sections. */
  cards: {
    publisher: {
      title: 'Publisher',
      note: 'This source follows its declared publisher. Manage captures and limits in Pipelines.',
    },
    profiles: {
      title: 'Profiles',
      note: 'Add a profile, then capture its posts when needed. Open its pipeline to inspect runs.',
    },
    sections: {
      title: 'Sections',
      note: 'Turn a section on to collect it. A section also turns on when a subscriber follows it.',
    },
  },
  readerNotReady: 'This source’s reader cannot collect on this server yet.',
  listingSections: 'Reading the sections this source’s reader lists…',
  manageProfile: 'Manage publisher pipeline',
  loadingSections: 'Loading the sections…',
  /** The columns of the sections table, which also name each field of a section on a narrow screen. */
  columns: {
    section: 'Section',
    collect: 'Collect',
    every: 'Every',
    check: 'Check for changes',
    stopAfter: 'Stop after',
  },
  collect: (section: string) => `Collect ${section}`,
  howOften: (section: string) => `How often ${section} is collected`,
  howOftenChecked: (section: string) => `How often ${section} is checked for changes`,
  pagesStopAfter: (section: string) => `Pages ${section} stops after`,
  noLimit: 'no limit',
  collectedByStages: 'Collected by stages',
  /** How often a section is checked for changes. */
  checks: { off: 'off', daily: 'daily', weekly: 'weekly' },
  notConfigured: 'Not configured',
  noSections: 'This source’s reader lists no sections.',
  /** The panels beside the sections. */
  readingAndPublisher: 'Reading and publisher',
  reading: 'Reading',
  source: 'Source',
  /** The state of a source that is read. */
  enabled: 'Enabled',
  pace: 'Reading pace',
  pausedUntil: 'Paused until',
  pauseReason: 'Pause reason',
  failuresInRow: 'Failures in a row',
  lastRefusal: 'Last refusal',
  modelProcessing: 'Model processing',
  /** The model processing of a source whose setting is not read. */
  modelUnavailable: 'Unavailable',
  /** A source's model processing mode. */
  modes: { off: 'Off', manual: 'Manual', auto: 'Automatic' },
  /** What a source's model processing mode lets happen. */
  modelNotes: {
    off: 'Nothing from this source is sent to a model, not even on an operator run.',
    manual:
      'Nothing queues on its own; operator runs that name its posts or list this source, and Post Content Processing stages started by hand, may use a model.',
    auto: 'New posts queue model processing, and scheduled Post Content Processing stages send saved text to their configured model.',
  },
  modelNoteUnknown: 'Model processing is unavailable until the source loads.',
  instance: 'Instance',
  turnedOn: 'Turned on for this instance',
  turnOff: 'Turn off',
  /** The confirm of turning a source's catalog entry off. */
  confirmOff: {
    title: (name: string) => `Turn off ${name}?`,
    effect:
      'It stops collecting, processing and delivering on this instance. Its posts, runs and settings stay, and Available can turn it back on.',
    /** Heads the names of the sources the entry set up. */
    covers: (count: number) => (count === 1 ? 'It covers this source:' : `It covers these ${count} sources:`),
    sources: 'Sources it covers',
    cancel: 'Cancel',
  },
  publisher: 'Publisher',
  publisherNotLoaded: 'Could not be loaded',
  name: 'Name',
  reader: 'Reader',
  fromRelease: (reader: string) => `${reader}, from an adapter release`,
  /** A source's saved publisher profiles and their capture. */
  capture: {
    title: 'Capture',
    loading: 'Loading capture settings…',
    unavailable: 'Capture settings are unavailable for this connection.',
    noProfiles: 'No publisher profiles configured.',
    nowOf: (name: string) => `Capture ${name} now`,
    now: 'Capture now',
    enabled: 'Enabled',
    enable: (name: string) => `Enable ${name}`,
    runsOnce: 'Capture now runs once using these saved limits.',
    history: 'View run history',
  },
  /** The form of one publisher profile and its run limits. */
  profile: {
    add: 'Add profile',
    create: 'Create pipeline',
    limits: 'Profile limits',
    save: 'Save limits',
    manualOnly: 'Saved for manual runs. No collection is scheduled.',
    /** The address field of a reader that gives it no name. */
    url: 'Profile URL',
  },
  /** The pipelines tab. */
  stages: {
    /** What an Instagram source's Post Content Processing does, by its mode. */
    processNotes: {
      auto: 'New posts are queued for tagging automatically.',
      manual: 'Posts are processed when an operator requests it.',
      off: 'Model processing is off for this source.',
    },
    modeUnknown: 'Model processing status is unavailable.',
    viewProcessed: 'View processed posts',
    noConnection: 'Source stages are unavailable for this connection.',
    noSections: 'Add a source section to configure its stages.',
    section: 'Section',
    loading: 'Loading stages…',
    none: 'No stages are configured.',
    pipelines: 'Section pipelines',
  },
  /** Language names by code where the browser may have none of its own; the other languages' browsers name theirs. */
  languageNames: {} as Readonly<Record<string, string>>,
};

/** The shape every language of these texts has. */
export type SettingsTexts = typeof EnglishSettings;
