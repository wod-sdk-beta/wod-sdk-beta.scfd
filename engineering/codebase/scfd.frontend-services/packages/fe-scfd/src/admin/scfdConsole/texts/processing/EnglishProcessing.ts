import { countEnglish } from '../../../../to-extract/foundation/i18n/PluralForms';

/** Contains the English words of what the AI passes made of a post. */
export const EnglishProcessing = {
  /** Subjects of a failed read. */
  read: {
    post: 'This processed post',
    captured: 'The captured post and its images',
    processors: 'The capture processors',
    categories: 'The collected categories',
    sourceCategories: 'This source’s categories',
  },
  /** A source's list of processed posts. */
  list: {
    search: 'Search processed posts',
    filter: 'Filter processed posts',
    refresh: 'Refresh processed',
    noMatch: 'No processed post matches',
    none: 'No processed posts yet',
    noneHint: 'Posts appear here once tags are ready.',
    /** The title that stands for a list that never loaded. */
    notLoaded: 'Could not load processed posts',
    /** What the toast says after a failed read: the first page, a refresh of it, a later page. */
    loadFailed: 'Could not load processed posts.',
    updateFailed: 'Could not update processed posts.',
    moreFailed: 'Could not load more processed posts.',
    newPosts: (count: number) => countEnglish(count, 'new processed post'),
    showMore: 'Show more',
    moreLoaded: (added: number) => `${added} more posts loaded`,
    moreLoadedOf: (added: number, loaded: number, total: number) => `${added} more posts loaded, ${loaded} of ${total}`,
    allLoaded: (loaded: number) => `All ${loaded} posts loaded`,
  },
  /** A processed post's card and picture head. */
  card: {
    untitled: 'Untitled processed post',
    noSubject: 'The tagging pass found no event or listing in this post.',
    /** Names the notes of a card that has tags and no extraction. */
    tagging: 'Tagging',
    taggingState: (state: string) => `Tagging ${state}`,
    badges: 'Processed post badges',
    headerBadges: 'Subject type and processing method',
    removed: 'removed',
    openListing: 'Open listing',
    openOriginal: 'Open the original post',
    openOriginalOf: (title?: string) => `Open the original of ${title ?? 'this post'}`,
    /** How many fields the passes were unsure of, after a `?`. */
    unsureCount: (count: number) => `${count} unsure`,
    unsureNames: (count: number, names: string) => `${count} unsure: ${names}`,
    /** A field a card is unsure of; English shows the server's own code. */
    unsureField: (field: string) => field,
  },
  /** A processed post's page. */
  page: {
    title: 'Processed post',
    back: (source?: string) => `Processed posts of ${source ?? 'the source'}`,
    loading: 'Reading the processed post…',
    openPost: 'Open the post',
    missing: 'This post is not processed yet',
    missingHint: 'No AI pass has read it.',
    header: 'Post header',
    language: (name: string) => `Post language · ${name}`,
    links: 'Links',
    postLink: 'Open post',
    originalLink: 'Open original',
  },
  /** The tags a pass gave a post. */
  tags: {
    title: 'Tags',
    confidence: 'Confidence',
    primaryDomain: 'Primary domain',
    otherDomains: 'Other domains',
    earlierText: 'tags from an earlier text',
    unsure: 'Unsure tags',
  },
  /** What an extraction pass read out of a post. */
  extraction: {
    title: 'Extraction',
    fields: 'Extracted fields',
    unsure: '? unsure',
    otherUnsure: 'Other unsure fields',
    /** A verbatim quote of the post, in the language's quotation marks. */
    quoted: (quote: string) => `“${quote}”`,
    labels: {
      name: 'Name',
      originalName: 'Original name',
      dates: 'Dates',
      place: 'Place',
      format: 'Format',
      access: 'Access',
      price: 'Price',
      registrationOpens: 'Registration opens',
      registrationDeadline: 'Registration deadline',
      status: 'Status',
      eventLanguage: 'Event language',
      offer: 'Offer',
      property: 'Property',
      advertisedUse: 'Advertised use',
      commercialType: 'Commercial type',
      level: 'Level',
      rooms: 'Rooms',
      area: 'Area',
      location: 'Location',
    },
    rentalTerms: {
      deposit: 'Deposit',
      minimumStay: 'Minimum stay',
      advanceRent: 'Advance rent',
      utilities: 'Utilities',
    },
    area: (squareMetres: number) => `${squareMetres} m²`,
  },
  /** The AI passes over a post, each with the figures of its model call. */
  passes: {
    title: 'Processing passes',
    names: { 'post-tags': 'Tags', 'extract-event': 'Event extraction', 'extract-listing': 'Listing extraction' },
    ran: 'Ran',
    ranAt: (date: string) => `Ran ${date}`,
    duration: 'Duration',
    cost: 'Cost',
    tokens: 'Tokens',
    prompt: 'Prompt',
    rule: 'Rule',
    run: 'Run',
    notLogged: 'not logged',
    noRow: 'The inference log holds no row for this answer',
    unpriced: 'unpriced',
    finalAttempt: (number: number, total: number) => `final attempt ${number} of ${total}`,
    previousAttempts: 'Previous attempts',
    otherAttempts: 'Other attempts',
  },
  /** A capture processor's result for a post. */
  capture: {
    reader: 'Capture reader',
    processed: 'processed',
    current: 'current capture',
    older: 'older capture',
    retriesStopped: 'Automatic retries stopped. Review the run before processing a new capture or prompt version.',
    noOutput: 'No completed output was saved for this attempt. See the run for its progress or error.',
    output: 'Output',
    outputFields: (count: number) => `Output · ${count} fields`,
    ids: (capture: string, link: string) => `Capture ${capture} · link ${link}`,
    /** How sure the processor is of one field. */
    fieldStatuses: {
      unknown: 'Not determined',
      absent: 'Explicitly absent',
      present: 'Stated',
      conflict: 'Conflicting statements',
    },
  },
  /** A pass SCFD gave up on. */
  parked: {
    gaveUp: (tries: number) => `Gave up after ${tries} tries`,
    lastError: (error: string) => `Last error: ${error}`,
    earlierAnswer: 'The answer shown is from an earlier try.',
    rerun: 'To try again, run on the host:',
  },
  /** Who answered, at what cost and speed. */
  answer: {
    unknownProvider: 'Unknown provider',
    sectionRule: 'Section rule',
    ruleBased: 'Rule-based',
    noModel: 'no model',
    /** A count in thousands; the value has its decimal point, `1.4`. */
    thousands: (value: string) => `${value}k`,
    /** A sum in dollars; the amount has its decimal point, `0.0003`. */
    dollars: (amount: string) => `$${amount}`,
    tokens: (count: string) => `${count} tok`,
    tokensIn: (count: string) => `${count} in`,
    tokensOut: (count: string) => `${count} out`,
    tagsLine: (line: string) => `tags ${line}`,
    eventLine: (line: string) => `event ${line}`,
    listingLine: (line: string) => `listing ${line}`,
    answered: (ago: string) => `answered ${ago}`,
  },
  /** The values of the server below are read by their codes; English shows most of them as their code. */
  noType: 'no type',
  tagFields: {
    subjectType: 'Subject type',
    domains: 'Domains',
    topics: 'Topics',
    /** The service flags the field as `timeframe`; a model names it by the answer's property, `timeframeType`. */
    timeframe: 'Timeframe',
    timeframeType: 'Timeframe',
    about: 'About',
    titleEn: 'English title',
  },
  timeframes: { upcoming: 'upcoming', ongoing: 'ongoing', past: 'past', evergreen: 'evergreen', unsure: 'unsure' },
  offers: {
    sale: 'sale',
    rent: 'rent',
    exchange: 'exchange',
    'rent-or-sale': 'rent-or-sale',
    'rent-to-own': 'rent-to-own',
    service: 'service',
    unsure: 'unsure',
  },
  /** How a pass ended. */
  statuses: { done: 'done', failed: 'failed', unavailable: 'unavailable' },
  /** Why a pass has no answer. */
  failureReasons: {
    schemaInvalid: 'schemaInvalid',
    refused: 'refused',
    notConfigured: 'notConfigured',
    unauthorized: 'unauthorized',
    rateLimited: 'rateLimited',
    timeout: 'timeout',
    network: 'network',
    providerUnavailable: 'providerUnavailable',
    badRequest: 'badRequest',
    providerFailed: 'providerFailed',
    aiUnavailable: 'aiUnavailable',
    noModel: 'noModel',
    budgetExhausted: 'budgetExhausted',
    useCaseMissing: 'useCaseMissing',
    useCaseIncompatible: 'useCaseIncompatible',
    promptUnavailable: 'promptUnavailable',
    answerInvalid: 'answerInvalid',
  },
  /** What kind of error ended one model call. */
  errorKinds: {
    unknown: 'unknown',
    network: 'network',
    timeout: 'timeout',
    rateLimited: 'rate limited',
    unauthorized: 'unauthorized',
    unavailable: 'unavailable',
    badRequest: 'bad request',
    contentFiltered: 'content filtered',
    invalidResponse: 'invalid response',
    schemaMismatch: 'schema mismatch',
    notConfigured: 'not configured',
  },
  /** How one model call ended. */
  outcomes: { succeeded: 'succeeded', failed: 'failed', refused: 'refused', schemaInvalid: 'invalid answer' },
};

/** The shape every language of these texts has. */
export type ProcessingTexts = typeof EnglishProcessing;
