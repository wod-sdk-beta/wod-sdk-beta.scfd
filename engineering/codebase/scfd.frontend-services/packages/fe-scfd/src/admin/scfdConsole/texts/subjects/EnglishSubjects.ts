import { countEnglish } from '../../../../to-extract/foundation/i18n/PluralForms';

/** The months by their number, as a date writes them. @internal */
const ShortMonths = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

/** The months by their number, as a heading writes them. @internal */
const LongMonths = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December',
];

/** Contains the English words of subjects, listings and events. */
export const EnglishSubjects = {
  /** Subjects of a failed read. */
  read: {
    subjects: 'The subjects',
    calendar: 'The calendar',
    subject: 'This subject',
    subjectPosts: 'This subject’s posts',
    morePosts: 'More posts',
  },
  list: 'Subjects',
  search: 'Search subjects by name',
  searchLabel: 'Search subjects',
  filters: 'Filter subjects',
  typeFilter: 'Subject type',
  yearFilter: 'Year',
  anyType: 'Any type',
  anyYear: 'Any year',
  types: { event: 'Events', listing: 'Listings' },
  viewSwitch: 'Subjects view',
  views: { list: 'List', calendar: 'Calendar' },
  loading: 'Loading subjects…',
  none: 'No subjects yet. They appear once posts are extracted.',
  noMatch: 'No subject matches.',
  count: (count: number) => countEnglish(count, 'subject'),
  /** The list's pages: beside the count while more wait, the new ones above, and the reads that failed. */
  pages: {
    loaded: (count: number) => `${countEnglish(count, 'subject')} loaded, more below`,
    showMore: 'Show more',
    newSubjects: (count: number) => countEnglish(count, 'new subject'),
    unavailable: 'Could not load subjects',
    notLoaded: 'Could not load subjects.',
    moreNotLoaded: 'Could not load more subjects.',
  },
  /** Beside the count, when the search stopped at its limit. */
  firstOnly: (limit: number) => `First ${limit} only. Narrow the search to see the rest.`,
  nothingOnCalendar: 'Nothing on the calendar for the next twelve months.',
  /** A year of a subject in a list row: how often it ran and how many posts it has. */
  yearTitle: (runs: number, posts: number) => `${runs} runs · ${posts} posts`,
  /** The predicted start of the next run, in a list row. */
  next: (date: string) => `next ${date}`,
  /** How often a subject ran. */
  runs: (count: number) => countEnglish(count, 'run'),
  /** A subject whose model carries no name. */
  unnamed: 'Subject',
  all: 'All subjects',
  loadingOne: 'Loading the subject…',
  notFound: 'Subject not found',
  notInWorkspace: 'This subject is not in the workspace you have open.',
  merged: 'The subject asked for was merged into this one.',
  factsLabel: 'Subject facts',
  facts: 'Facts',
  cadence: 'Cadence',
  /** How sure the cadence is. */
  sure: (percent: number) => `${percent}% sure`,
  nextRun: 'Next run',
  posts: 'Posts',
  postsFrom: (posts: number, sources: number) => `${posts} from ${countEnglish(sources, 'source')}`,
  seen: 'Seen',
  alsoKnownAs: 'Also known as',
  occurrences: 'Occurrences',
  nothingThisYear: 'Nothing recorded this year.',
  untitledPost: 'Untitled post',
  unknownSource: 'Unknown source',
  showMore: 'Show more posts',
  loadingMore: 'Loading…',
  /** The type of a subject, and what a tagging pass takes a post for. */
  kinds: { event: 'event', listing: 'listing', none: 'other post', unsure: 'unsure' },
  cadences: {
    annual: 'Every year',
    semiannual: 'Twice a year',
    quarterly: 'Every quarter',
    monthly: 'Every month',
    irregular: 'Irregular',
    unknown: 'Cadence unknown',
  },
  /** Where a subject stands; its pill shows any but `active`. */
  statuses: { active: 'active', sold: 'sold', withdrawn: 'withdrawn' },
  /** A run by its status; `unknown` is a subject's word and `unsure` an extraction's. */
  occurrenceStatuses: {
    scheduled: 'scheduled',
    cancelled: 'cancelled',
    postponed: 'postponed',
    held: 'held',
    unknown: 'unknown',
    unsure: 'unsure',
  },
  /** A run the cadence predicted, which no source has announced. */
  predicted: 'predicted',
  /** What a post does for its subject. */
  roles: { announcement: 'announcement', update: 'update', report: 'report', mention: 'mention', unsure: 'unsure' },
  /** An update with what it changed. */
  updated: (changes: string) => `update: ${changes}`,
  updates: {
    dates: 'dates',
    place: 'place',
    price: 'price',
    program: 'program',
    registration: 'registration',
    deadline: 'deadline',
    results: 'results',
    status: 'status',
    unsure: 'unsure',
  },
  /** The months by their number: inside a date, and at the head of a calendar's month. */
  months: { inDate: ShortMonths, heading: LongMonths },
  monthOfYear: (month: string, year: string) => `${month} ${year}`,
  /** A date known only to its year. */
  yearAlone: (year: string) => year,

  /** A listing's facts, on a card and on the post page. */
  listing: {
    factsLabel: 'Property facts',
    placeLabel: 'Place',
    /** The general category a Posts card labels a listing with. */
    category: 'real estate',
    /** A price the source states with no number. */
    negotiable: 'Negotiable',
    priceFrom: (price: string) => `From ${price}`,
    priceUpTo: (price: string) => `Up to ${price}`,
    area: (value: string) => `${value} m²`,
    squareMetre: 'm²',
    height: (value: string) => `${value} m`,
    floorOfFloors: (floor: number, floors: number) => `Floor ${floor} of ${floors}`,
    floor: (floor: number) => `Floor ${floor}`,
    buildingFloors: (floors: number) => `${floors} building floors`,
    checkFloor: 'Check floor',
    rooms: (count: number) => countEnglish(count, 'room'),
    builtThrough: (year: number) => `Through ${year}`,
    /** What a rent price covers. */
    periods: { hour: 'hour', night: 'night', day: 'day', week: 'week', month: 'month', year: 'year' },
    /** The currencies a card draws as a glyph, read out by name. */
    currencies: { USD: 'US Dollar', EUR: 'Euro', RUB: 'Russian Ruble', UZS: 'Uzbekistani Som' },
    offers: {
      rent: 'for rent',
      sale: 'for sale',
      exchange: 'for exchange',
      'rent-or-sale': 'rent or sale',
      'rent-to-own': 'rent to own',
    },
    spaceUses: { residential: 'Residential', commercial: 'Commercial', mixed: 'Mixed use' },
    commercialTypes: {
      office: 'Office',
      retail: 'Retail',
      warehouse: 'Warehouse',
      industrial: 'Industrial',
      'food-service': 'Food service',
    },
    spaceLevels: { basement: 'Basement', 'semi-basement': 'Semi-basement' },
    propertyTypes: {
      apartment: 'Apartment',
      house: 'House',
      room: 'Room',
      townhouse: 'Townhouse',
      cottage: 'Cottage',
      villa: 'Villa',
      land: 'Land',
      office: 'Office',
      retail: 'Retail',
      warehouse: 'Warehouse',
      parking: 'Parking',
      other: 'Other',
      'bed-space': 'Bed-space',
      commercial: 'Commercial',
      basement: 'Basement',
      unsure: 'Unsure',
    },
    marketSegments: { newBuild: 'New Build', resale: 'Resale', other: 'Other' },
    constructions: {
      brick: 'Brick',
      panel: 'Panel',
      monolith: 'Monolith',
      block: 'Block',
      wood: 'Wood',
      other: 'Other',
    },
    finishings: { shell: 'Shell', preFinish: 'Pre Finish', finished: 'Finished', other: 'Other' },
    renovations: {
      euro: 'Euro',
      designer: 'Designer',
      average: 'Average',
      needsRepair: 'Needs Repair',
      other: 'Other',
    },
    furnishings: { unfurnished: 'Unfurnished', partial: 'Partial', furnished: 'Furnished', other: 'Other' },
    bathrooms: { separate: 'Separate', combined: 'Combined', other: 'Other' },
    layouts: {
      studio: 'Studio',
      multiLevel: 'Multi Level',
      penthouse: 'Penthouse',
      compactFamily: 'Compact Family',
      other: 'Other',
    },
    roomConnectivity: { separate: 'Separate', adjacent: 'Adjacent', mixed: 'Mixed', other: 'Other' },
    features: {
      kitchen: 'Kitchen',
      internet: 'Internet',
      balcony: 'Balcony',
      refrigerator: 'Refrigerator',
      airConditioning: 'Air Conditioning',
      washingMachine: 'Washing Machine',
      television: 'Television',
      cableTv: 'Cable Tv',
      landline: 'Landline',
      medicalFacility: 'Medical Facility',
      school: 'School',
      playground: 'Playground',
      kindergarten: 'Kindergarten',
      transitStop: 'Transit Stop',
      park: 'Park',
      entertainment: 'Entertainment',
      dining: 'Dining',
      parking: 'Parking',
      shops: 'Shops',
      gas: 'Gas',
      water: 'Water',
      electricity: 'Electricity',
      heating: 'Heating',
      sewer: 'Sewer',
    },
    /** What the source states wrongly or twice. */
    flags: {
      floorExceedsBuildingFloors: 'The stated floor exceeds the building’s floor count.',
      livingAreaExceedsTotalArea: 'The stated living area exceeds the total.',
      livingPlusKitchenExceedsTotalArea: 'The stated living and kitchen areas together exceed the total.',
      implausibleApartmentArea: 'The stated total area is unusually large for an apartment.',
      priceRangeReversed: 'The stated price range is reversed.',
      priceCurrencyConflict: 'The source supplies different currencies for the asking price.',
      priceAmountConflict: 'The source supplies different amounts for the asking price.',
      buildYearConflict: 'Construction and handover values differ.',
      unconfirmedZeroPrice: 'The publisher did not confirm that this offer is free.',
    },
  },

  /** A listing's page: the panels of its parsed facts. */
  page: {
    panels: { property: 'Property', building: 'Building and finish' },
    labels: {
      property: 'Property',
      market: 'Market',
      rooms: 'Rooms',
      floor: 'Floor',
      totalArea: 'Total area',
      livingArea: 'Living area',
      kitchenArea: 'Kitchen area',
      lotArea: 'Lot area',
      layout: 'Layout',
      bathroom: 'Bathroom',
      ceilingHeight: 'Ceiling height',
      construction: 'Construction',
      builtOrHandover: 'Built or handed over',
      handover: 'Handover',
      yearBuilt: 'Year built',
      finish: 'Finish',
      renovation: 'Renovation',
      furnishing: 'Furnishing',
    },
    /** Where a feature is found. */
    scopes: { unit: 'In the unit', building: 'In the building', complex: 'In the complex', nearby: 'Nearby' },
    /** The name of a feature group's panel; `scope` comes in lower case. */
    features: (scope: string) => `Features: ${scope}`,
    description: 'Description',
    review: 'Source values needing review',
  },

  /** A listing's first offer and its terms. */
  offer: {
    label: 'Offer',
    rent: 'Rent',
    askingPrice: 'Asking price',
    previousPrice: 'Previous price',
    currencyUnstated: 'currency unstated',
    commission: 'Commission',
    applies: 'Applies',
    noCommission: 'None',
    negotiable: 'Negotiable',
    yes: 'Yes',
    no: 'No',
  },

  /** What an extraction found of an event. */
  event: {
    formats: {
      expo: 'expo',
      'trade-fair': 'trade-fair',
      runway: 'runway',
      festival: 'festival',
      competition: 'competition',
      conference: 'conference',
      market: 'market',
      exhibition: 'exhibition',
      workshop: 'workshop',
      concert: 'concert',
      other: 'other',
      unsure: 'unsure',
    },
    access: { free: 'free', ticketed: 'ticketed', application: 'application', unknown: 'unknown' },
    /** How a date or a rental term is known. */
    certainties: {
      stated: 'stated',
      estimated: 'estimated',
      present: 'present',
      absent: 'absent',
      conflict: 'conflict',
    },
    language: (languages: string) => `Event language · ${languages}`,
  },
};

/** The shape every language of these texts has. */
export type SubjectsTexts = typeof EnglishSubjects;
