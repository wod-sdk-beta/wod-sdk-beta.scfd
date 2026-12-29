import { countEnglish } from '../../../../to-extract/foundation/i18n/PluralForms';

/** Contains the English words of the source lists, publishers and a source's own page. */
export const EnglishSources = {
  /** Subjects of a failed read. */
  read: {
    sources: 'The sources',
    publishers: 'The publishers',
    available: 'The available sources',
    source: 'The source',
    imagePolicy: 'The media policy',
  },
  /** A source whose name is not loaded. */
  unnamed: 'Source',
  search: 'Search sources',
  searchCount: (count: number) => `Search ${count} sources`,
  noMatch: 'No source matches',
  /** The count beside the search of a source list. */
  listSummary: { match: '{matched} of {total} sources' },
  /** The count beside a tab's filters, where the list's noun needs no naming. */
  filterSummary: { match: '{matched} of {total}' },
  /** The Sources page. */
  gallery: {
    label: 'Sources',
    heading: 'Content Publishers',
    /** The state filters, by the filter's key. */
    filters: {
      all: 'All',
      collecting: 'Running',
      needsAttention: 'Needs attention',
      healthy: 'Idle',
      idle: 'Manual or disabled',
      neverCollected: 'Never collected',
    },
    activeLimit: 'Limit to active sources',
    activeOnly: 'Active only',
    stateFilter: 'Filter by state',
    refresh: 'Refresh sources',
    loading: 'Loading sources…',
    none: 'No sources yet',
    noneDescription: "Sources arrive with SCFD's readers, one adapter release each; nothing is typed in here.",
    noMatchDescription: 'Try changing the filters.',
    clearFilters: 'Clear filters',
  },
  /** The registered sources this instance has not turned on. */
  available: {
    label: 'Available sources',
    forOperators: 'Available is for operators',
    forOperatorsDescription: 'An SCFD operator chooses which registered sources this instance uses.',
    search: 'Search available sources',
    refresh: 'Refresh available sources',
    loading: 'Loading available sources…',
    allOn: 'Every registered source is turned on.',
    allOnDescription: 'A source a later release registers shows up here, off until you turn it on.',
    none: 'This instance offers no sources.',
    noneDescription: 'Sources stored earlier stay readable, but this instance reads none of them.',
    noMatchDescription: 'Try another search.',
    clearSearch: 'Clear search',
    itsSources: 'Its sources',
    turnOn: 'Turn on',
    turnOnName: (name: string) => `Turn on ${name}`,
    turnOnDenied: 'Only an SCFD operator who manages sources can turn a source on.',
    /** The kinds of sources in the catalog: each one's pill and the heading of its list. */
    kinds: {
      events: { pill: 'events', heading: 'Events' },
      listings: { pill: 'listings', heading: 'Listings' },
    },
    channels: (count: number) => countEnglish(count, 'channel'),
    off: 'turned off',
    offSince: (date: string) => `turned off ${date}`,
  },
  publishers: {
    title: 'Publishers',
    description:
      'A publisher collects its channels or branches in this workspace. Each source keeps its own posts and schedules.',
    loading: 'Loading publishers…',
    none: 'No publishers yet.',
    /** The last entry of the Sources page: the sources filed under no publisher. */
    other: 'Other',
    otherDescription: 'Sources not filed under a publisher yet.',
    /** The same entry when the publishers could not be read. */
    all: 'All sources',
    allDescription: 'Their publishers are not read.',
    newCount: (count: number) => `+${count} new`,
    nothingNew: 'nothing new',
    showSources: (name: string) => `Show the sources of ${name}`,
    matching: (matching: number, total: number) => `${matching} of ${countEnglish(total, 'source')} match`,
    readWays: 'How its sources are read',
    allActivity: 'Activity for all sources of this publisher',
    empty: "No sources under this publisher yet. File one on the source's Settings.",
  },
  /** A source's own page. */
  page: {
    /** Its tabs, by the tab's key. */
    tabs: {
      overview: 'Overview',
      posts: 'Posts',
      processed: 'Processed',
      pipelines: 'Pipelines',
      runs: 'Runs',
      settings: 'Settings',
    },
    tabList: 'Source sections',
    loading: 'Loading the source…',
    settingsDenied: 'Settings are for operators',
    settingsDeniedDescription: 'An SCFD operator changes how a source is collected.',
    turnedOff: 'This source is turned off',
    turnedOffDescription:
      'Its entry is turned off on this instance, so it collects nothing. Its posts, runs and settings stay, and Available can turn it back on.',
    available: 'Available',
    notFound: 'Source not found',
    notFoundDescription: 'This source is not among the sources you can see.',
    allSources: 'All sources',
  },
  /** The header card of a source's page. */
  header: {
    label: 'Source',
    openSite: 'Open the site',
    openSource: 'Open source',
    lastWeek: 'last 7 days',
    pausedUntil: (when: string) => `Reading paused until ${when}`,
    refused: (when: string) => `The site refused a read ${when}`,
    failuresInRow: (count: number) => `${countEnglish(count, 'failure')} in a row`,
  },
  /** What a source is doing when no state of its own says more. */
  states: {
    notAvailable: 'Not available',
    notConfigured: 'Not configured',
    manual: 'Manual',
    sectionsPaused: 'Sections paused',
  },
  /** The states of a source that nothing here changes, by its status. */
  sourceStates: {
    unavailable: 'Unavailable',
    previewUnavailable: 'Preview unavailable',
    quotaExhausted: 'Quota exhausted',
    retired: 'Retired',
  },
  /** What a source is doing, by the overview's status. */
  overviewStates: {
    needsAttention: 'Needs attention',
    collecting: 'Running',
    healthy: 'Idle',
  },
  /** Why a source of a host that lacks its package runs nothing. */
  unavailableReason: 'This host has not loaded the package that reads this source. Collected posts stay readable.',
  /** Why a source's reading cannot be switched, by its status. */
  pauseReasons: {
    unavailable: 'This source is unavailable. Its reading state cannot be changed here.',
    previewUnavailable: 'This source is unavailable for preview. Its reading state cannot be changed here.',
    quotaExhausted: 'This source is out of reading quota. Its reading state cannot be changed here.',
    retired: 'This source is retired. Its reading state cannot be changed here.',
  },
  /** The same for a status this console does not know, in the words of its code. */
  pauseReasonOther: (state: string) => `This source is ${state}. Its reading state cannot be changed here.`,
  /** A source's channel, by how it is read. */
  platforms: {
    site: 'Website',
    telegram: 'Telegram',
    instagram: 'Instagram',
    social: 'Social network',
    branch: 'Branch',
  },
  /** An icon's title: how a source is read. */
  readMethods: {
    site: 'read from its website',
    telegram: 'read from Telegram',
    instagram: 'read from Instagram',
    social: 'read from a social network',
    branch: 'a branch',
  },
  /** An icon's title for a website, by what is read there. */
  websiteReadMethods: {
    page: 'read from its website, from a page',
    sitemap: 'read from its website, from its sitemap',
    feed: 'read from its website, from a feed',
    api: 'read from its website, from an API',
  },
  /** The words of a source's reading and collection controls, in lower case. */
  controls: {
    RunNow: 'run now',
    LastSuccessfulCollection: 'last successful collection',
    NextScheduledRun: 'next scheduled run',
    NoCollectionYet: 'no collection yet',
    NotScheduled: 'not scheduled',
    Scheduled: 'scheduled',
    Due: 'due',
    StartFailed: "couldn't start",
    StopFailed: "couldn't stop",
  },
  /** What a switch of a source says once it is done. */
  turnedOn: (name: string) => `${name} is turned on.`,
  turnedOff: (name: string) => `${name} is turned off.`,
  paceSaved: (seconds: number) => `Reading pace saved: a page every ${seconds} s.`,
  /** The sizes post images are generated in. */
  imagePolicy: {
    denied: 'Only SCFD operators can change this policy.',
    filesOff: 'The Files connection is off. The saved sizes will apply when it is enabled.',
    sizes: 'Post image sizes',
    sizesDescription:
      'Generate one WebP per selected size for new post images. Files keeps the original and skips sizes wider than it.',
    /** Each size by its code. */
    presets: { s1: 'Thumbnail', s2: 'Small card', s3: 'Card', s4: 'Wide card', s5: 'Detail' },
    branding: 'Source branding keeps its original size.',
    save: 'Save sizes',
    saved: 'Saved for newly collected posts.',
    notSaved: 'The media policy could not be saved.',
    loading: 'Loading media policy…',
  },
};

/** The shape every language of these texts has. */
export type SourcesTexts = typeof EnglishSources;
