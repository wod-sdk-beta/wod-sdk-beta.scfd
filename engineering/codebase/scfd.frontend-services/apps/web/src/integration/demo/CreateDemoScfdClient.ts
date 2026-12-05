import { createScfdClient, type ScfdClient } from '@wow-two-beta/fe-scfd/kit';
import {
  type CatalogPostSourceHostModel,
  type CatalogPostSourceKind,
  type CatalogPostSourceModel,
  type PipelineModel,
  type PostModel,
  type PostRevisionModel,
  type RunModel,
  type ScheduleModel,
  type PostSourceAttentionModel,
  type PostSourceFamily,
  type PostPublisherModel,
  type PostSourceHealthModel,
  type PostSourceImagePolicy,
  type PostSourceImagePreset,
  type PostSourceModel,
  type PostSourceOverviewModel,
  type PostSourcePostModel,
  type PostSourcePostQuery,
  type PostSourceSectionOverviewModel,
  type PostSourceStageSummaryModel,
  type PostSourceSummaryModel,
  type PostSourceSummarySectionModel,
  PostState,
  ScheduleMode,
  PostSourcePostSort,
  WorkKind,
  PostSourceState,
  PipelineState,
  SubscriptionState,
  CatalogPostSourceState,
  FetchOutcome,
  RunReason,
  PostSourcePostFilterKey,
  MentionKind,
  MediaKind,
  PostKind,
  RunStatus,
  PostSourceReadiness,
} from '@wow-two-beta/fe-scfd/contracts';
import {
  PostPublisherKeyMaxLength,
  PostPublisherKeyPattern,
  PostSourceRunLimits,
  PostSourceScopeSchemaId,
} from '@wow-two-beta/fe-scfd/contracts';
import { demoSubjects, demoProcessedCount, demoProcessedPage, demoProcessedPost } from './DemoAiData';
import { DemoResource, DemoItem, DemoSegment, DemoHttpMethod } from './DemoRoute';

/** Milliseconds in one day. @internal */
const MillisecondsPerDay = 86_400_000;

/** Days in one week. @internal */
const DaysPerWeek = 7;

/** Minutes in one day. @internal */
const MinutesPerDay = 1440;

/** Minutes in one hour. @internal */
const MinutesPerHour = 60;

/** The days the demo calendar heatmap reaches back (days). @internal */
const HeatmapWindowDays = 371;

/** The characters of an ISO date (`2026-11-21`). @internal */
const IsoDateLength = 10;

/** The longest search text the demo reads (characters). @internal */
const SearchMaxLength = 200;

/** The demo page size when a query names none (posts). @internal */
const DefaultPageLimit = 30;

/** The demo source posts read when the url names no limit (posts). @internal */
const DefaultPostSourcePostsLimit = 200;

/** The demo events read when the url names no limit (events). @internal */
const DefaultEventsLimit = 50;

/** Every plus sign. @internal */
const PlusSigns = /\+/g;

/** Every slash. @internal */
const Slashes = /\//g;

/** The padding at the end of a base64 text. @internal */
const TrailingPadding = /=+$/;

/** Every dash. @internal */
const Dashes = /-/g;

/** Every underscore. @internal */
const Underscores = /_/g;

/** An ISO-8601 duration of days, hours and minutes. @internal */
const DayHourMinuteDuration = /^P(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?)?$/;

/** Every run of characters that are not word characters. @internal */
const NonWordRuns = /\W+/g;

/** A Cyrillic letter. @internal */
const CyrillicScript = /\p{Script=Cyrillic}/u;

/** One synthetic source: its publisher, how it is read, the sections its reader lists and its earlier daily posts. */
interface DemoPostSource {
  readonly name: string;
  readonly handle: string;
  readonly family: PostSourceFamily;
  readonly publisher: string;
  readonly sections: readonly { readonly label: string; readonly path: string }[];
  /** New posts on each of the 13 days before today, oldest first. */
  readonly history?: readonly number[];
}

/**
 * Twelve sources of seven publishers, as the iteration 1 mocks show them, all turned on; only Afisha.uz is collected.
 * A thirteenth, Kultura.uz, belongs to a catalog entry the instance turned off, so the Sources page leaves it out.
 */
const DemoPostSources: readonly DemoPostSource[] = [
  {
    name: 'Afisha.uz',
    handle: 'www.afisha.uz',
    family: 'site',
    publisher: 'Afisha',
    sections: [
      { label: 'Fashion', path: '/ru/fashion' },
      { label: 'Exhibitions', path: '/ru/exhibitions' },
      { label: 'Concerts', path: '/ru/concerts' },
      { label: 'Theatre', path: '/ru/theatre' },
      { label: 'Festivals', path: '/ru/festivals' },
      { label: 'For children', path: '/ru/kids' },
    ],
    history: [0, 2, 0, 1, 3, 0, 0, 4, 1, 0, 2, 0, 5],
  },
  { name: 'Afisha Telegram', handle: 'afisha_uz', family: 'telegram', publisher: 'Afisha', sections: [] },
  { name: 'Afisha Instagram', handle: 'afisha.uz', family: 'instagram', publisher: 'Afisha', sections: [] },
  {
    name: 'Anons.uz',
    handle: 'anons.uz',
    family: 'site',
    publisher: 'Anons',
    sections: [
      { label: 'Concerts', path: '/concerts' },
      { label: 'Exhibitions', path: '/exhibitions' },
    ],
  },
  { name: 'Anons Telegram', handle: 'anonsuz', family: 'telegram', publisher: 'Anons', sections: [] },
  {
    name: 'uzexpocentre.uz',
    handle: 'uzexpocentre.uz',
    family: 'site',
    publisher: 'Uzexpocentre',
    sections: [{ label: 'Exhibitions', path: '/en/exhibitions' }],
  },
  { name: 'Craft fair site', handle: 'craftfair.uz', family: 'site', publisher: 'Craft fair', sections: [] },
  { name: 'Craft fair Instagram', handle: 'craftfair.uz', family: 'instagram', publisher: 'Craft fair', sections: [] },
  { name: 'Teplo · branch 1', handle: 'teplo.uz/chilonzor', family: 'site', publisher: 'Teplo', sections: [] },
  { name: 'Teplo · branch 2', handle: 'teplo.uz/yunusobod', family: 'site', publisher: 'Teplo', sections: [] },
  {
    name: 'caex.uz',
    handle: 'caex.uz',
    family: 'site',
    publisher: 'CAEx',
    sections: [{ label: 'Calendar', path: '/calendar' }],
  },
  {
    name: 'olx.uz',
    handle: 'olx.uz',
    family: 'listing',
    publisher: 'OLX',
    sections: [{ label: 'Events', path: '/events' }],
  },
  {
    name: 'Kultura.uz',
    handle: 'kultura.uz',
    family: 'site',
    publisher: 'Kultura',
    sections: [{ label: 'Events', path: '/events' }],
  },
];

/** The catalog entry each publisher's sources belong to, and what the entry collects. */
const DemoCatalogOf: Readonly<Record<string, { key: string; kind: CatalogPostSourceKind }>> = {
  Afisha: { key: 'ocharo.afisha', kind: 'events' },
  Anons: { key: 'ocharo.anons', kind: 'events' },
  Uzexpocentre: { key: 'ocharo.uzexpocentre', kind: 'events' },
  'Craft fair': { key: 'ocharo.craftfair', kind: 'events' },
  Teplo: { key: 'marketplace.teplo', kind: 'listings' },
  CAEx: { key: 'ocharo.caex', kind: 'events' },
  OLX: { key: 'marketplace.olx_uz', kind: 'listings' },
  Kultura: { key: 'ocharo.kultura', kind: 'events' },
};

/** The entry the instance turned off, so its source stays registered but out of the Sources page. */
const DemoOffKey = 'ocharo.kultura';

/** Registered sources the instance has never turned on: three publishers of events and two listing sites. */
const DemoNewEntries: readonly {
  readonly key: string;
  readonly name: string;
  readonly description: string;
  readonly kind: CatalogPostSourceKind;
  readonly hosts: readonly CatalogPostSourceHostModel[];
  readonly channels: number;
}[] = [
  {
    key: 'ocharo.city_philharmonic',
    name: 'City Philharmonic',
    description: 'Concerts of the city philharmonic.',
    kind: 'events',
    hosts: [{ family: 'site', handle: 'city-philharmonic.example' }],
    channels: 2,
  },
  {
    key: 'ocharo.opera_theatre',
    name: 'Opera and Ballet Theatre',
    description: 'Performances and premieres.',
    kind: 'events',
    hosts: [
      { family: 'site', handle: 'opera-theatre.example' },
      { family: 'telegram', handle: 'operatheatre_uz' },
    ],
    channels: 3,
  },
  {
    key: 'ocharo.kassa_tickets',
    name: 'Kassa Tickets',
    description: 'Ticket sales for concerts and shows.',
    kind: 'events',
    hosts: [{ family: 'site', handle: 'kassa.example' }],
    channels: 4,
  },
  {
    key: 'marketplace.birbir_uz',
    name: 'BirBir',
    description: 'Classified listings.',
    kind: 'listings',
    hosts: [{ family: 'listing', handle: 'birbir.uz' }],
    channels: 3,
  },
  {
    key: 'marketplace.domtut_uz',
    name: 'Domtut',
    description: 'Homes to rent and to buy.',
    kind: 'listings',
    hosts: [{ family: 'listing', handle: 'domtut.uz' }],
    channels: 2,
  },
];

/** A seed publisher's key, its name in snake_case; the declare route takes only a stated key. */
const demoKeyOf = (name: string): string =>
  name
    .normalize('NFKD')
    .toLowerCase()
    .replace(/[\u0300-\u036f\u02bb\u02bc\u2018\u2019'`]/g, '')
    .replace(/[^a-z0-9]+/g, '_')
    .replace(/^_+|_+$/g, '')
    .slice(0, PostPublisherKeyMaxLength)
    .replace(/_+$/, '');

/** Numbers a seed publisher's key past the ones other publishers hold. */
const freeDemoKey = (key: string, taken: readonly string[]): string => {
  let candidate = key;
  for (let ordinal = 2; taken.includes(candidate); ordinal++)
    candidate = `${key.slice(0, 63 - String(ordinal).length).replace(/_+$/, '')}_${ordinal}`;
  return candidate;
};

/** Each publisher's line on its tile. */
const DemoPublishers: readonly { readonly name: string; readonly description: string }[] = [
  { name: 'Afisha', description: 'Event listings across Uzbekistan.' },
  { name: 'Anons', description: 'Event announcements.' },
  { name: 'Uzexpocentre', description: 'Exhibition venue calendar.' },
  { name: 'Craft fair', description: 'Craft fairs and markets.' },
  { name: 'Teplo', description: 'A store with several branches.' },
  { name: 'CAEx', description: 'Exhibition venue calendar.' },
  { name: 'OLX', description: 'Classified listings.' },
  { name: 'Kultura', description: 'Culture listings.' },
];

/**
 * The runs that capture post details, as the service's `PostSourceCollectionSelection.DetailsKinds`: only they cover a
 * source's posts, so a source's last collection is the newest of them. Discovery pages through the listing without the
 * details, and processing works on stored posts.
 */
const DemoDetailsKinds: ReadonlySet<RunModel['kind']> = new Set(['capture', 'postFollowUpCapture']);

/** A synthetic poster as an inline SVG, so the demo draws a post's images without reaching the network. */
function poster(from: string, to: string, label: string) {
  const svg =
    `<svg xmlns="http://www.w3.org/2000/svg" width="640" height="400" viewBox="0 0 640 400">` +
    `<defs><linearGradient id="g" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="${from}"/>` +
    `<stop offset="1" stop-color="${to}"/></linearGradient></defs><rect width="640" height="400" fill="url(#g)"/>` +
    `<circle cx="510" cy="110" r="74" fill="#fff" fill-opacity=".16"/>` +
    `<circle cx="560" cy="300" r="120" fill="#000" fill-opacity=".08"/>` +
    `<text x="320" y="210" text-anchor="middle" font-family="Helvetica, Arial, sans-serif" font-size="40" font-weight="700" fill="#fff">${label}</text>` +
    `<text x="320" y="248" text-anchor="middle" font-family="Helvetica, Arial, sans-serif" font-size="20" fill="#fff" fill-opacity=".75">synthetic image</text>` +
    `</svg>`;
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svg)}`;
}

/** A post's images as `media`, each of kind `image`. */
function images(...urls: string[]) {
  return { media: urls.map((url) => ({ kind: MediaKind.Image, url })) };
}

/** Creates an isolated, synthetic service for UI development. Its transport never reaches the network. */
export function createDemoScfdClient(): ScfdClient {
  const now = () => new Date().toISOString();
  let sequence = 40;
  const id = () => '00000000-0000-4000-8000-' + String(sequence++).padStart(12, '0');
  const fixed = (n: number) => '00000000-0000-4000-8000-' + String(n).padStart(12, '0');
  const tenantId = fixed(1);
  const ago = (minutes: number) => new Date(Date.now() - minutes * 60_000).toISOString();
  const tenants = [{ id: tenantId, slug: 'ocharo', name: 'Ocharo', state: 'active', createdAtUtc: ago(60 * 24 * 30) }];
  /** A publisher declared at `at` and not saved since. */
  const declaredAt = (at: string) => ({ isDeclared: true, createdAt: at, updatedAt: at });
  const publishers: PostPublisherModel[] = DemoPublishers.map((publisher, index) => ({
    id: fixed(100 + index),
    key: demoKeyOf(publisher.name),
    ...publisher,
    ...declaredAt(ago(60 * 24 * 30)),
  }));
  /** The id of the publisher of this name, declared on first use, as the service files a set-up source under its site's. */
  const postPublisherId = (name: string) => {
    const known = publishers.find((publisher) => publisher.name === name);
    if (known) return known.id;
    const row: PostPublisherModel = {
      id: id(),
      key: freeDemoKey(
        demoKeyOf(name),
        publishers.map((publisher) => publisher.key),
      ),
      name,
      description: null,
      ...declaredAt(now()),
    };
    publishers.push(row);
    return row.id;
  };

  /** The demo sources, one per entry of `sources`, in the same order: what each is and how it is read. */
  const demoPostSources: DemoPostSource[] = [...DemoPostSources];
  let postSourceSequence = 200;
  /** Builds a registered source from its demo record; a catalog source is off while its entry is. */
  const postSourceOf = (demo: DemoPostSource, turnedOn = true): PostSourceModel => ({
    id: fixed(postSourceSequence++),
    handle: demo.handle,
    name: demo.name,
    postPublisherId: postPublisherId(demo.publisher),
    ...(DemoCatalogOf[demo.publisher] ? { catalogKey: DemoCatalogOf[demo.publisher]!.key } : {}),
    turnedOn,
    family: demo.family,
    posture: 'ownFetch',
    permission: 'open',
    robotsPolicy: 'obey',
    aiAllowed: false,
    modelProcessing: 'off',
    authority: 50,
    retentionClass: 'standard',
    capabilityPolicy: {},
    state: demo.publisher === 'Kultura' ? 'paused' : 'active',
    stateSinceUtc: ago(60 * 24 * 30),
    createdAtUtc: ago(60 * 24 * 30),
  });
  const sources: PostSourceModel[] = DemoPostSources.map((demo) => postSourceOf(demo, demo.publisher !== 'Kultura'));
  const demoOf = (postSourceId: string) => demoPostSources[sources.findIndex((source) => source.id === postSourceId)];
  const sectionUrl = (demo: DemoPostSource, path: string) => `https://${demo.handle.split('/')[0]}${path}`;
  const health = new Map<string, PostSourceHealthModel>(
    sources.map((source) => [
      source.id,
      { hostKey: source.handle.split('/')[0]!, minDelayMs: 5000, consecutiveFailures: 0 },
    ]),
  );

  /** An entry as the instance keeps it, before the sources it set up are listed. */
  type DemoCatalogRow = Omit<CatalogPostSourceModel, 'postSources'>;
  const catalogRows: DemoCatalogRow[] = [
    ...Object.entries(DemoCatalogOf).map(([publisher, { key, kind }]): DemoCatalogRow => {
      const members = DemoPostSources.filter((demo) => demo.publisher === publisher);
      const off = key === DemoOffKey;
      return {
        key,
        catalog: key.split('.')[0]!,
        name: publisher,
        description: DemoPublishers.find((row) => row.name === publisher)?.description ?? 'Events and announcements.',
        kind,
        hosts: members.map((demo) => ({ family: demo.family, handle: demo.handle })),
        channels: members.reduce((total, demo) => total + Math.max(1, demo.sections.length), 0),
        state: off ? 'off' : 'on',
        changedAtUtc: ago(off ? 60 * 24 * 3 : 60 * 24 * 30),
        changedBy: off ? 'demo-operator' : 'existing',
      };
    }),
    ...DemoNewEntries.map((entry): DemoCatalogRow => ({
      ...entry,
      catalog: entry.key.split('.')[0]!,
      state: 'new',
      changedAtUtc: null,
      changedBy: null,
    })),
  ];
  /** An entry with the sources it set up on this instance. */
  const entryOf = (row: DemoCatalogRow): CatalogPostSourceModel => ({
    ...row,
    postSources: sources
      .filter((source) => source.catalogKey === row.key)
      .map((source) => ({ postSourceId: source.id, name: source.name ?? source.handle })),
  });
  /**
   * Turns an entry on or off. A `new` entry is set up first: one source per address, with no sections and no
   * schedules, as the service sets one up. Neither switch changes a source's pause, so an `off` entry resumes as it was.
   */
  function switchCatalogEntry(row: DemoCatalogRow, turnedOn: boolean) {
    if (turnedOn && row.state === CatalogPostSourceState.New) {
      for (const host of row.hosts) {
        const demo: DemoPostSource = {
          name: host.handle,
          handle: host.handle,
          family: host.family as PostSourceFamily,
          publisher: row.name,
          sections: [],
        };
        demoPostSources.push(demo);
        const source = { ...postSourceOf(demo), catalogKey: row.key };
        sources.push(source);
        health.set(source.id, { hostKey: source.handle, minDelayMs: 5000, consecutiveFailures: 0 });
      }
    }
    for (const [index, source] of sources.entries())
      if (source.catalogKey === row.key) sources[index] = { ...source, turnedOn };
    const next: DemoCatalogRow = {
      ...row,
      state: (turnedOn ? 'on' : 'off') satisfies CatalogPostSourceState,
      changedAtUtc: now(),
      changedBy: 'demo-operator',
    };
    catalogRows[catalogRows.indexOf(row)] = next;
    return next;
  }

  const afisha = sources[0]!;
  const schedule = (kind: ScheduleModel['kind'], every: string): ScheduleModel => ({
    id: id(),
    kind,
    mode: 'interval',
    every,
    enabled: true,
    timeZone: 'Asia/Tashkent',
  });
  const pipelines: PipelineModel[] = [
    { name: 'Afisha · Fashion', label: 'Fashion', path: '/ru/fashion', at: 5 },
    { name: 'Afisha · Exhibitions', label: 'Exhibitions', path: '/ru/exhibitions', at: 6 },
  ].map((row) => ({
    id: fixed(row.at),
    postSourceId: afisha.id,
    name: row.name,
    state: 'active',
    pinned: true,
    ai: 'off',
    scopeKey: row.path,
    scope: { url: `https://www.afisha.uz${row.path}`, restrictToPath: true, parameters: {} },
    limits: { maxPages: 5 },
    steps: {},
    schedules: [schedule('capture', 'PT6H'), schedule('check', 'P1D')],
    createdAtUtc: ago(60 * 24 * 14),
  }));
  const [fashion, exhibitions] = pipelines as [PipelineModel, PipelineModel];

  const run = (
    pipeline: PipelineModel,
    minutesAgo: number,
    status: RunModel['status'],
    counts: Partial<RunModel>,
  ): RunModel => ({
    id: id(),
    pipelineId: pipeline.id,
    kind: 'capture',
    trigger: 'schedule',
    status,
    queuedAtUtc: ago(minutesAgo + 2),
    startedAtUtc: ago(minutesAgo + 1),
    finishedAtUtc: ago(minutesAgo),
    captured: 0,
    unchanged: 0,
    discovered: 0,
    failed: 0,
    pages: 1,
    requests: 1,
    bytes: 2048,
    ...counts,
  });
  const runs: RunModel[] = [
    run(fashion, 48, 'partial', { captured: 4, discovered: 23, pages: 5, completionReason: RunReason.PageLimit }),
    run(exhibitions, 48, 'completed', { captured: 4, discovered: 26, unchanged: 22, pages: 3 }),
    run(fashion, 49, 'completed', { kind: 'refresh', captured: 1, unchanged: 3, pages: 1 }),
    run(exhibitions, 60 * 6 + 48, 'failed', {
      failed: 1,
      fetchOutcome: FetchOutcome.FetchTimeout,
      message: 'the site did not answer within 30 seconds',
    }),
    run(fashion, 8 * 60 + 40, 'completed', { captured: 4, discovered: 4, pages: 1 }),
  ];

  /** The language a synthetic title is written in: Cyrillic is Russian, Latin English. */
  const languageOf = (title: string) => ({ code: CyrillicScript.test(title) ? 'ru' : 'en', mixed: false });

  /** A synthetic post of Afisha.uz, first seen `minutesAgo`. */
  const post = (
    pipeline: PipelineModel,
    title: string,
    kind: PostKind,
    minutesAgo: number,
    extra: Partial<PostModel['base']> = {},
    revision = 1,
  ): PostModel => {
    const postId = id();
    return {
      id: postId,
      state: 'live',
      revision,
      base: { schema: 'wow2.post.v1', kind, title, language: languageOf(title), ...extra },
      links: [
        {
          id: id(),
          postSourceId: afisha.id,
          externalKey: postId,
          url: `${pipeline.scope.url}/${postId.slice(-4)}`,
          role: 'primary',
          state: 'live',
          capturedAtUtc: ago(minutesAgo),
        },
      ],
      fieldSources: {},
      firstSeenAtUtc: ago(minutesAgo),
      lastChangedAtUtc: ago(minutesAgo),
    };
  };
  const posts: { post: PostModel; pipelineId: string; startsAt?: string; endsAt?: string; goneAt?: string }[] = [
    {
      post: post(
        fashion,
        'Показ мод The Fashion Show Line 2026',
        'event',
        49,
        {
          dates: [{ role: 'start', value: '2026-11-21T12:00:00Z', precision: 'minute' }],
          location: {
            mentions: [
              { text: 'Дворец творчества молодёжи', kind: 'venue' },
              { text: 'Ташкент', kind: 'city' },
              { text: 'просп. Мустакиллик, 2', kind: 'address' },
            ],
          },
          prices: [{ raw: '150 000 сум', currency: 'UZS', role: 'ticket', free: false }],
          text: 'Показ осенних коллекций ташкентских дизайнеров.',
          postedAt: { value: '2026-10-14T09:00:00Z', precision: 'day' },
          ...images(
            poster('#1f4d3a', '#7fae8f', 'Fashion Show Line'),
            poster('#3b2d5c', '#b07aa1', 'Backstage'),
            poster('#5c3b2d', '#d9a066', 'The runway'),
          ),
        },
        2,
      ),
      pipelineId: fashion.id,
      startsAt: '2026-11-21T12:00:00Z',
    },
    ...(
      [
        ['Autumn collections at a Tashkent showroom', images(poster('#2d3e5c', '#8fa7c9', 'Autumn collections'))],
        ['Five local designers to follow', images(poster('#5c2d3e', '#c98fa7', 'Five designers'))],
        ['A guide to the season’s fabrics', {}],
      ] as const
    ).map(([title, extra]) => ({ post: post(fashion, title, PostKind.News, 48, extra), pipelineId: fashion.id })),
    {
      post: post(
        exhibitions,
        'Ceramics of Rishtan: a retrospective',
        PostKind.Event,
        48,
        images(poster('#1d4f6b', '#6fb3c9', 'Rishtan ceramics'), poster('#6b4a1d', '#c9a36f', 'The glaze room')),
      ),
      pipelineId: exhibitions.id,
      startsAt: ago(60 * 24 * 3),
      endsAt: ago(-60 * 24 * 10),
    },
    ...[
      'Inside the new photography hall',
      'What to see at the museum this month',
      'Textile art on show in Bukhara',
    ].map((title) => ({ post: post(exhibitions, title, PostKind.News, 48), pipelineId: exhibitions.id })),
  ];
  // Put the two footer review cases first while keeping the existing demo posts' IDs.
  const dateExamples = [
    {
      title: 'Demo: One-day exhibition last year',
      startsAt: '2025-11-18',
      endsAt: '2025-11-18',
      postedAt: '2025-11-01',
      image: poster('#334a5e', '#7394a5', 'One day'),
    },
    {
      title: 'Demo: Exhibition across two years',
      startsAt: '2026-03-05',
      endsAt: '2027-06-10',
      postedAt: '2026-07-21',
      image: poster('#564131', '#ba9266', 'Date range'),
    },
  ];
  posts.unshift(
    ...dateExamples.map(({ title, startsAt, endsAt, postedAt, image }) => ({
      post: post(exhibitions, title, 'event', 47, {
        dates: [
          { role: 'start', value: startsAt, precision: 'day' },
          { role: 'end', value: endsAt, precision: 'day' },
        ],
        postedAt: { value: postedAt, precision: 'day' },
        ...images(image),
      }),
      pipelineId: exhibitions.id,
      startsAt,
      endsAt,
    })),
  );
  /** Gone at the source `goneMinutesAgo`: the post stays saved, marked gone, and sorts by that time under Deleted. */
  const gone = (entry: (typeof posts)[number], goneMinutesAgo: number): (typeof posts)[number] => ({
    ...entry,
    post: {
      ...entry.post,
      state: 'gone',
      links: entry.post.links.map((link) => ({ ...link, state: 'gone' })),
      lastChangedAtUtc: ago(goneMinutesAgo),
    },
    goneAt: ago(goneMinutesAgo),
  });
  // News and listing posts, an Uzbek one, and a few gone posts, so every general filter and sort shows something.
  posts.push(
    {
      post: post(fashion, 'Tashkent Fashion Week dates announced', 'news', 30, {
        text: 'The spring week runs over five days at Humo Arena.',
        postedAt: { value: ago(60 * 26).slice(0, IsoDateLength), precision: 'day' },
      }),
      pipelineId: fashion.id,
    },
    gone(
      {
        post: post(fashion, 'Showroom space for rent in Yunusabad', 'listing', 60 * 24 * 4, {
          text: 'A 120 m² ground-floor showroom, monthly lease.',
          ...images(poster('#4a3b2d', '#c9a36f', 'Showroom')),
        }),
        pipelineId: fashion.id,
      },
      60 * 3,
    ),
    {
      post: post(exhibitions, 'Gallery hall available for private exhibitions', 'listing', 60 * 24 * 2, {
        text: 'Two connected halls near Amir Temur square, by the day or the week.',
      }),
      pipelineId: exhibitions.id,
    },
    gone(
      {
        post: post(exhibitions, 'Музей искусств продлил часы работы', 'news', 60 * 24 * 6, {
          text: 'По пятницам музей открыт до 21:00.',
        }),
        pipelineId: exhibitions.id,
      },
      60 * 24,
    ),
    {
      post: post(exhibitions, "Toshkentda yangi ko'rgazma ochildi", 'news', 60 * 5, {
        language: { code: 'uz', mixed: false },
        text: "Ko'rgazma bir oy davom etadi.",
      }),
      pipelineId: exhibitions.id,
    },
  );
  posts.splice(
    posts.findIndex((entry) => entry.post.base.title === 'A guide to the season’s fabrics'),
    1,
    gone(
      posts.find((entry) => entry.post.base.title === 'A guide to the season’s fabrics')!,
      60 * 24 * 2 + 30,
    ),
  );
  const revisions = new Map<string, PostRevisionModel[]>(
    posts.map(({ post: row }) => [
      row.id,
      row.revision === 2
        ? [
            { revision: 2, at: ago(49), changed: ['location'] },
            { revision: 1, at: ago(8 * 60 + 40), changed: ['created'] },
          ]
        : [{ revision: 1, at: row.firstSeenAtUtc, changed: ['created'] }],
    ]),
  );

  const subscriptions: Record<string, unknown>[] = [fashion, exhibitions].map((pipeline) => ({
    id: id(),
    tenantId,
    pipelineId: pipeline.id,
    schema: 'wow2.event.v1',
    mode: 'pull',
    state: 'active',
    context: {},
    createdAtUtc: ago(60 * 24 * 10),
  }));
  const events = posts.map(({ post: row }, index) => ({
    cursor: String(index + 1),
    eventId: id(),
    subscriptionId: subscriptions[0]!.id,
    type: 'post.new',
    postId: row.id,
    revision: row.revision,
    occurredAtUtc: row.firstSeenAtUtc,
    data: row.base,
  }));
  const stages = new Map<string, number>();

  /**
   * Three more sources run by stages, so every state the Overview reads shows somewhere. Anons.uz needs the operator:
   * its host is paused after three refusals in a row, Concerts' discovery failed, its processing was cancelled and
   * 12 found links wait for a Post FollowUp Capture, Exhibitions' discovery is overdue and its processing is running.
   * uzexpocentre.uz failed once. caex.uz is healthy.
   */
  const postSourceByHandle = (handle: string) => sources.find((source) => source.handle === handle)!;
  const [anons, uzexpo, caex] = [
    postSourceByHandle('anons.uz'),
    postSourceByHandle('uzexpocentre.uz'),
    postSourceByHandle('caex.uz'),
  ];
  const StageDefaults = {
    postPreviewCapture: { batchSize: 5, walk: 'new' as const },
    postFollowUpCapture: { batchSize: 20, gapMs: 250, parallel: 4 },
    postContentProcessing: { batchSize: 20 },
  };
  /** An enabled stage schedule; a stored next time stands in for a scheduler that has not caught up. */
  const stageSchedule = (kind: keyof typeof StageDefaults, every: string, nextDueAtUtc?: string): ScheduleModel => ({
    ...schedule(kind, every),
    stage: StageDefaults[kind],
    ...(nextDueAtUtc ? { nextDueAtUtc } : {}),
  });
  const stagePipeline = (
    source: PostSourceModel,
    at: number,
    label: string,
    path: string,
    schedules: ScheduleModel[],
  ): PipelineModel => ({
    id: fixed(at),
    postSourceId: source.id,
    name: `${source.name ?? source.handle} · ${label}`,
    state: 'active',
    pinned: true,
    ai: 'off',
    scopeKey: path,
    scope: { url: `https://${source.handle}${path}`, restrictToPath: true, parameters: {} },
    limits: { maxPages: 5 },
    steps: {},
    schedules,
    createdAtUtc: ago(60 * 24 * 14),
  });
  const concerts = stagePipeline(anons, 7, 'Concerts', '/concerts', [stageSchedule('postPreviewCapture', 'PT15M')]);
  const anonsExhibitions = stagePipeline(anons, 8, 'Exhibitions', '/exhibitions', [
    stageSchedule('postPreviewCapture', 'PT6H', ago(60 * 24 * 3)),
    stageSchedule('postContentProcessing', 'PT5M'),
  ]);
  const halls = stagePipeline(uzexpo, 9, 'Exhibitions', '/en/exhibitions', [
    stageSchedule('postPreviewCapture', 'PT2H'),
    stageSchedule('postContentProcessing', 'P1D'),
  ]);
  const calendar = stagePipeline(caex, 10, 'Calendar', '/calendar', [
    stageSchedule('postPreviewCapture', 'PT1H'),
    stageSchedule('postContentProcessing', 'PT6H'),
  ]);
  pipelines.push(concerts, anonsExhibitions, halls, calendar);
  const refused = {
    kind: 'postPreviewCapture' as const,
    failed: 1,
    fetchOutcome: FetchOutcome.RateLimited,
    completionReason: RunReason.SourceOutcome,
    message: 'the host answered 429 Too Many Requests',
  };
  /** The run the demo keeps in progress: it never advances, so the Overview always has a running stage to show. */
  const processing: RunModel = {
    ...run(anonsExhibitions, 0, 'running', { kind: 'postContentProcessing', captured: 6 }),
    finishedAtUtc: undefined,
  };
  const heldRuns = new Set([processing.id]);
  runs.push(
    run(concerts, 35, 'failed', refused),
    run(concerts, 50, 'failed', refused),
    run(concerts, 65, 'failed', refused),
    run(concerts, 120, 'cancelled', {
      kind: 'postContentProcessing',
      completionReason: RunReason.Cancelled,
      captured: 2,
    }),
    processing,
    run(anonsExhibitions, 7, 'completed', { kind: 'postContentProcessing', captured: 5, unchanged: 1 }),
    run(anonsExhibitions, 60 * 24 * 3 + 60 * 6, 'completed', { kind: 'postPreviewCapture', discovered: 18, pages: 2 }),
    run(halls, 25, 'failed', {
      kind: 'postPreviewCapture',
      failed: 1,
      fetchOutcome: FetchOutcome.FetchTimeout,
      completionReason: RunReason.SourceOutcome,
      message: 'the site did not answer within 30 seconds',
    }),
    run(halls, 145, 'completed', { kind: 'postPreviewCapture', discovered: 9, pages: 1 }),
    run(halls, 60 * 5, 'completed', { kind: 'postContentProcessing', captured: 4 }),
    run(calendar, 20, 'completed', { kind: 'postPreviewCapture', discovered: 14, pages: 2 }),
    run(calendar, 60, 'completed', { kind: 'postContentProcessing', captured: 3, unchanged: 11 }),
    run(calendar, 80, 'completed', { kind: 'postPreviewCapture', discovered: 3, pages: 1 }),
  );
  /**
   * New posts per UTC day the demo keeps no post for, by source, so the Overview's activity grid has a history:
   * a source's 13-day `history`, and caex.uz's earlier weeks below.
   */
  const pastNewPosts = new Map<string, Map<string, number>>();
  const utcDayAgo = (days: number) =>
    new Date(Date.now() - days * MillisecondsPerDay).toISOString().slice(0, IsoDateLength);
  const addPastNewPosts = (postSourceId: string, day: string, count: number) => {
    if (count <= 0) return;
    const days = pastNewPosts.get(postSourceId) ?? new Map<string, number>();
    days.set(day, (days.get(day) ?? 0) + count);
    pastNewPosts.set(postSourceId, days);
  };
  sources.forEach((source, index) =>
    demoPostSources[index]?.history?.forEach((count, at, history) =>
      addPastNewPosts(source.id, utcDayAgo(history.length - at), count),
    ),
  );
  /**
   * caex.uz's Calendar over 22 earlier weeks, from 9 days back so its last week stays healthy: Post Preview Capture runs most days,
   * processing on three days in four, new posts that vary from none to dozens, two days with a failed discovery and two
   * with new posts but no run. Its ids sit apart from the demo's sequence, so every later id stays put.
   */
  let pastSequence = 0;
  const NewPostsPattern = [0, 2, 5, 1, 9, 0, 14, 3, 7, 26, 4, 0, 11];
  for (let daysAgo = 9; daysAgo <= 9 + 7 * 22; daysAgo += 1) {
    const day = utcDayAgo(daysAgo);
    const newPosts = NewPostsPattern[daysAgo % NewPostsPattern.length]!;
    if (daysAgo % 9 === 4) continue;
    if (daysAgo === 12 || daysAgo === 41) {
      addPastNewPosts(caex.id, day, 6);
      continue;
    }
    addPastNewPosts(caex.id, day, newPosts);
    const kinds: RunModel['kind'][] = [
      ...Array.from({ length: 1 + (daysAgo % 3) }, () => 'postPreviewCapture' as const),
      ...Array.from({ length: daysAgo % 4 === 0 ? 0 : 1 + (daysAgo % 2) }, () => 'postContentProcessing' as const),
    ];
    kinds.forEach((kind, at) => {
      const finished = new Date(`${day}T${String(9 + at).padStart(2, '0')}:30:00Z`).getTime();
      const failed = kind === WorkKind.PostPreviewCapture && at === 0 && (daysAgo === 23 || daysAgo === 61);
      runs.push({
        id: `00000000-0000-4000-8001-${String((pastSequence += 1)).padStart(12, '0')}`,
        pipelineId: calendar.id,
        kind,
        trigger: 'schedule',
        status: failed ? 'failed' : 'completed',
        queuedAtUtc: new Date(finished - 120_000).toISOString(),
        startedAtUtc: new Date(finished - 60_000).toISOString(),
        finishedAtUtc: new Date(finished).toISOString(),
        captured: kind === WorkKind.PostContentProcessing ? newPosts : 0,
        unchanged: kind === WorkKind.PostContentProcessing ? 6 : 0,
        discovered: kind === WorkKind.PostPreviewCapture ? newPosts + 8 : 0,
        failed: failed ? 1 : 0,
        pages: 1,
        requests: 1,
        bytes: 2048,
        ...(failed
          ? {
              fetchOutcome: FetchOutcome.FetchTimeout,
              completionReason: RunReason.SourceOutcome,
              message: 'the site did not answer within 30 seconds',
            }
          : {}),
      });
    });
  }
  health.set(anons.id, {
    ...health.get(anons.id)!,
    pausedUntil: ago(-100),
    pauseReason: FetchOutcome.RateLimited,
    consecutiveFailures: 3,
    lastRefusal: {
      at: ago(35),
      outcome: FetchOutcome.RateLimited,
      message: 'The host answered 429 Too Many Requests.',
    },
  });
  health.set(uzexpo.id, { ...health.get(uzexpo.id)!, consecutiveFailures: 1 });
  /** Found links waiting for a details capture, per section, as the Post FollowUp Capture stage counts them: queued and failed apart. */
  const backlog = new Map([[concerts.id, { pending: 10, failed: 2 }]]);
  /** The Post FollowUp Capture stage's `pending` and `failed` for a section; none waiting when it has no backlog. */
  const backlogOf = (pipelineId: string) => backlog.get(pipelineId) ?? { pending: 0, failed: 0 };

  /** Mirrors `RunAttention.Matches`: failed, interrupted, or partial for a reason other than its page or item limit. */
  const needsAttention = (row: RunModel) =>
    row.status === RunStatus.Failed ||
    row.status === RunStatus.Interrupted ||
    (row.status === RunStatus.Partial &&
      row.completionReason !== RunReason.PageLimit &&
      row.completionReason !== RunReason.ItemLimit);
  /** Writes the opaque token after a run: base64url of its queue time and id, as the service's keyset tokens are. */
  const runToken = (row: RunModel) =>
    btoa(JSON.stringify([row.queuedAtUtc, row.id]))
      .replace(PlusSigns, '-')
      .replace(Slashes, '_')
      .replace(TrailingPadding, '');
  /** Reads a token back to the queue time and id it continues after; `undefined` for one no page answered with. */
  const readRunToken = (token: string): readonly [string, string] | undefined => {
    try {
      const keys: unknown = JSON.parse(atob(token.replace(Dashes, '+').replace(Underscores, '/')));
      return Array.isArray(keys) &&
        keys.length === 2 &&
        typeof keys[0] === 'string' &&
        !Number.isNaN(Date.parse(keys[0])) &&
        typeof keys[1] === 'string'
        ? [keys[0], keys[1]]
        : undefined;
    } catch {
      return undefined;
    }
  };
  /**
   * Pages a source's synthetic runs as `GET api/post-sources/{id}/runs` does: newest queued first, the id breaking a tie,
   * filtered by pipeline, attention and a finished-time range, with the source's counts per pipeline over the whole
   * history.
   */
  const postSourceRuns = (postSourceId: string, params: URLSearchParams): Response => {
    if (!sources.some((source) => source.id === postSourceId))
      return Response.json({ title: 'Not found in this demo workspace' }, { status: 404 });
    const token = params.get('pageToken');
    const after = token ? readRunToken(token) : undefined;
    if (token && !after)
      return Response.json(
        { title: 'The page token is not valid; start again from the first page.', messageKey: 'PageTokenInvalid' },
        { status: 400 },
      );
    const asked = params.has('pageSize') ? Number(params.get('pageSize')) : PostSourceRunLimits.default;
    const size = Number.isFinite(asked)
      ? Math.min(PostSourceRunLimits.max, Math.max(1, Math.trunc(asked)))
      : PostSourceRunLimits.default;
    const own = pipelines
      .filter((pipeline) => pipeline.postSourceId === postSourceId)
      .map((pipeline) => pipeline.id)
      .sort();
    const history = runs
      .filter((row) => own.includes(row.pipelineId))
      .map((row) => ({ ...row, needsAttention: needsAttention(row) }))
      .sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || (b.id < a.id ? -1 : b.id > a.id ? 1 : 0));
    const counted = own.map((pipelineId) => {
      const rows = history.filter((row) => row.pipelineId === pipelineId);
      return { pipelineId, all: rows.length, needsAttention: rows.filter((row) => row.needsAttention).length };
    });
    const pipelineId = params.get('pipelineId');
    const attention = params.get('needsAttention');
    const from = params.has('from') ? Date.parse(params.get('from')!) : undefined;
    const to = params.has('to') ? Date.parse(params.get('to')!) : undefined;
    if (Number.isNaN(from) || Number.isNaN(to) || (from !== undefined && to !== undefined && from >= to))
      return Response.json({ title: 'The range is not valid.', messageKey: 'Validation' }, { status: 400 });
    /** A range keeps the runs that finished inside `[from, to)`, so it drops the active ones. */
    const inRange = (row: RunModel) => {
      if (from === undefined && to === undefined) return true;
      const finished = row.finishedAtUtc ? Date.parse(row.finishedAtUtc) : Number.NaN;
      return !Number.isNaN(finished) && (from === undefined || finished >= from) && (to === undefined || finished < to);
    };
    const matching = history.filter(
      (row) =>
        (!pipelineId || row.pipelineId === pipelineId) &&
        (attention === null || row.needsAttention === (attention === 'true')) &&
        inRange(row),
    );
    const rest = after
      ? matching.filter((row) => row.queuedAtUtc < after[0] || (row.queuedAtUtc === after[0] && row.id < after[1]))
      : matching;
    const items = rest.slice(0, size);
    const last = items[items.length - 1];
    return reply({
      items,
      pageSize: size,
      ...(rest.length > size && last ? { nextPageToken: runToken(last) } : {}),
      totalCount: matching.length,
      counts: {
        all: history.length,
        needsAttention: history.filter((row) => row.needsAttention).length,
        pipelines: counted,
      },
    });
  };

  /** Minutes in an ISO-8601 interval, for the next collection. @internal */
  const minutesOf = (every?: string) => {
    const match = every?.match(DayHourMinuteDuration);
    return match
      ? Number(match[1] ?? 0) * MinutesPerDay + Number(match[2] ?? 0) * MinutesPerHour + Number(match[3] ?? 0)
      : 0;
  };
  const enabledEvery = (pipeline: PipelineModel, kind: ScheduleModel['kind']) =>
    pipeline.schedules.find((row) => row.kind === kind && row.enabled)?.every;
  const runAt = (row: RunModel) => row.finishedAtUtc ?? row.queuedAtUtc;
  const postFollowUpCaptureOf = (row: RunModel) => ({
    runId: row.id,
    pipelineId: row.pipelineId,
    kind: row.kind,
    ...(row.trigger ? { trigger: row.trigger } : {}),
    at: runAt(row),
    status: row.status as 'completed',
    ...(row.completionReason ? { reason: row.completionReason } : {}),
    newPosts: row.captured,
    found: row.discovered,
  });

  /** Builds a source's overview from the demo's own records, as the service does from its tables. */
  const overviewOf = (source: PostSourceModel): PostSourceOverviewModel => {
    const demo = demoOf(source.id)!;
    const own = pipelines.filter((pipeline) => pipeline.postSourceId === source.id);
    const ownRuns = runs.filter((row) => own.some((pipeline) => pipeline.id === row.pipelineId));
    const sectionRows: PostSourceSectionOverviewModel[] = own.map((pipeline) => {
      const captureEvery = enabledEvery(pipeline, 'capture');
      const checkEvery = enabledEvery(pipeline, 'check');
      const readable = source.state === PostSourceState.Active && pipeline.state === PipelineState.Active;
      const collecting = readable && !!captureEvery;
      const postFollowUpCaptureKind = readable
        ? (pipeline.schedules.find((row) => row.kind === WorkKind.Capture && row.enabled)?.kind ??
          (['postFollowUpCapture', 'postPreviewCapture', 'postContentProcessing'] as const).find((kind) =>
            pipeline.schedules.some((row) => row.kind === kind && !row.stage?.disabled),
          ))
        : undefined;
      const last = ownRuns.find((row) => row.pipelineId === pipeline.id);
      const lastCapture = ownRuns.find((row) => row.pipelineId === pipeline.id && row.kind === WorkKind.Capture);
      const maxPages = Number(pipeline.limits['maxPages']);
      return {
        pipelineId: pipeline.id,
        name: pipeline.name ?? source.handle,
        ...(pipeline.scope.url ? { url: pipeline.scope.url } : {}),
        collecting,
        ...(postFollowUpCaptureKind ? { postFollowUpCaptureKind } : {}),
        paused: pipeline.state === PipelineState.Paused,
        ...(captureEvery ? { captureEvery } : {}),
        ...(checkEvery ? { checkEvery } : {}),
        ...(Number.isFinite(maxPages) && maxPages > 0 ? { maxPages } : {}),
        ...(last ? { lastRun: postFollowUpCaptureOf(last) } : {}),
        ...(collecting
          ? {
              nextDueAt: new Date(
                new Date(lastCapture ? runAt(lastCapture) : now()).getTime() + minutesOf(captureEvery) * 60_000,
              ).toISOString(),
            }
          : {}),
        posts: posts.filter((row) => row.pipelineId === pipeline.id).length,
        subscribers: subscriptions.filter(
          (row) => row.pipelineId === pipeline.id && row.state === SubscriptionState.Active,
        ).length,
      };
    });
    const details = ownRuns.filter((row) => DemoDetailsKinds.has(row.kind));
    const lastPostFollowUpCapture = details[0];
    const lastSuccessfulPostFollowUpCapture = details.find(
      (row) => row.status === RunStatus.Completed || row.status === RunStatus.Partial,
    );
    const nextPostFollowUpCaptureAt = sectionRows
      .map((row) => row.nextDueAt)
      .filter((value): value is string => !!value)
      .sort()[0];
    const host = health.get(source.id)!;
    const paused = !!host.pausedUntil && new Date(host.pausedUntil) > new Date();
    const state = paused
      ? 'needsAttention'
      : ownRuns.some((row) => row.status === RunStatus.Queued || row.status === RunStatus.Running)
        ? 'collecting'
        : host.consecutiveFailures >= 3 || lastPostFollowUpCapture?.status === RunStatus.Failed
          ? 'needsAttention'
          : sectionRows.some((row) => row.collecting)
            ? 'healthy'
            : 'idle';
    const today = new Date().toDateString();
    const fresh = posts.filter(
      (row) =>
        own.some((pipeline) => pipeline.id === row.pipelineId) &&
        new Date(row.post.firstSeenAtUtc).toDateString() === today,
    ).length;
    return {
      postSourceId: source.id,
      name: source.name ?? source.handle,
      family: source.family,
      handle: source.handle,
      postPublisherId: source.postPublisherId,
      ...(source.catalogKey ? { catalogKey: source.catalogKey } : {}),
      state,
      postSourceState: source.state,
      permission: source.permission,
      ...(lastPostFollowUpCapture ? { lastPostFollowUpCapture: postFollowUpCaptureOf(lastPostFollowUpCapture) } : {}),
      ...(lastSuccessfulPostFollowUpCapture
        ? { lastSuccessfulPostFollowUpCapture: postFollowUpCaptureOf(lastSuccessfulPostFollowUpCapture) }
        : {}),
      ...(nextPostFollowUpCaptureAt ? { nextPostFollowUpCaptureAt } : {}),
      processedCount: demoProcessedCount(postSourcePosts(source.id)),
      newPostsDaily: [...(demo.history ?? Array.from({ length: 13 }, () => 0)), fresh],
      sections: sectionRows,
      health: host,
    };
  };

  const StageKinds = ['postPreviewCapture', 'postFollowUpCapture', 'postContentProcessing'] as const;
  const FinishedStatuses: readonly RunModel['status'][] = [
    'completed',
    'partial',
    'failed',
    'cancelled',
    'interrupted',
  ];
  const ActiveStatuses: readonly RunModel['status'][] = ['queued', 'running', 'paused'];
  const demoStarted = Date.now();
  const isAutomatic = (row: ScheduleModel) =>
    row.enabled && row.mode !== ScheduleMode.Manual && row.stage?.disabled !== true;
  /** When a stage schedule comes due: its stored time, else rolled forward from its newest run by its interval. */
  const stageNextDue = (row: ScheduleModel, newest?: RunModel) => {
    if (row.nextDueAtUtc) return row.nextDueAtUtc;
    const every = minutesOf(row.every) * 60_000;
    if (!every) return undefined;
    const base = newest ? new Date(runAt(newest)).getTime() : demoStarted;
    return new Date(base + Math.max(1, Math.ceil((Date.now() - base) / every)) * every).toISOString();
  };
  const SeverityOrder = { danger: 0, warning: 1 } as const;
  /** The failed run's fetch outcome as an attention row's reason, when the run had one. */
  const outcomeReason = (runId: string) => {
    const reason = runs.find((row) => row.id === runId)?.fetchOutcome;
    return reason ? { reason } : {};
  };

  /**
   * Builds `GET api/post-sources/{id}/summary` from the demo's own runs, schedules, backlog and host health, as the service
   * does: each available section's three stages, what needs the operator, and the days with any run or new post.
   */
  const summaryOf = (source: PostSourceModel): PostSourceSummaryModel => {
    const own = pipelines.filter((pipeline) => pipeline.postSourceId === source.id);
    const ownRuns = runs
      .filter((row) => own.some((pipeline) => pipeline.id === row.pipelineId))
      .sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || (b.id < a.id ? -1 : b.id > a.id ? 1 : 0));
    const sections: PostSourceSummarySectionModel[] = own
      .filter((pipeline) => source.state === PostSourceState.Active && pipeline.state === PipelineState.Active)
      .map((pipeline) => ({
        pipelineId: pipeline.id,
        name: pipeline.name ?? source.handle,
        ...(pipeline.scope.url ? { url: pipeline.scope.url } : {}),
        subscribers: subscriptions.filter(
          (row) => row.pipelineId === pipeline.id && row.state === SubscriptionState.Active,
        ).length,
        stages: StageKinds.map((kind): PostSourceStageSummaryModel => {
          const stageRuns = ownRuns.filter((row) => row.pipelineId === pipeline.id && row.kind === kind);
          const last = stageRuns.find((row) => FinishedStatuses.includes(row.status));
          const active = stageRuns.find((row) => ActiveStatuses.includes(row.status));
          const driver = pipeline.schedules.find((row) => row.kind === kind && isAutomatic(row));
          const nextDueAt = driver ? stageNextDue(driver, stageRuns[0]) : undefined;
          const every = minutesOf(driver?.every) * 60_000;
          return {
            kind,
            mode: driver ? 'scheduled' : 'onDemand',
            ...(driver?.every ? { every: driver.every } : {}),
            ...(last ? { lastRun: postFollowUpCaptureOf(last) } : {}),
            ...(active ? { activeRun: postFollowUpCaptureOf(active) } : {}),
            ...(nextDueAt ? { nextDueAt } : {}),
            overdue: !!nextDueAt && every > 0 && Date.now() - new Date(nextDueAt).getTime() > every,
            ...(kind === WorkKind.PostFollowUpCapture ? backlogOf(pipeline.id) : {}),
          };
        }),
      }));

    const attention: PostSourceAttentionModel[] = [];
    for (const section of sections)
      for (const stage of section.stages) {
        const where = { pipelineId: section.pipelineId, stageKind: stage.kind };
        const last = stage.lastRun;
        const ended = last?.status as RunModel['status'] | undefined;
        // A cancelled or interrupted run resolves itself, and the header shows a late schedule: neither is attention.
        if (last && ended === RunStatus.Failed)
          attention.push({
            kind: 'stageFailed',
            severity: 'danger',
            ...where,
            at: last.at,
            ...outcomeReason(last.runId),
          });
        // The backlog item counts the queued and the failed items together, as the service does.
        const waiting = (stage.pending ?? 0) + (stage.failed ?? 0);
        if (
          stage.kind === WorkKind.PostFollowUpCapture &&
          waiting > 0 &&
          ended !== RunStatus.Completed &&
          ended !== RunStatus.Partial
        )
          attention.push({ kind: 'backlog', severity: 'warning', ...where, count: waiting });
      }
    const host = health.get(source.id)!;
    const failedRuns = ownRuns.filter((row) => row.status === RunStatus.Failed);
    if (host.consecutiveFailures > 0)
      attention.push({
        kind: 'consecutiveFailures',
        severity: host.consecutiveFailures >= 3 ? 'danger' : 'warning',
        count: host.consecutiveFailures,
        ...(failedRuns[0] ? { at: runAt(failedRuns[0]) } : {}),
      });
    if (host.pausedUntil && new Date(host.pausedUntil) > new Date())
      attention.push({
        kind: 'hostPaused',
        severity: 'warning',
        ...(host.pauseReason ? { reason: host.pauseReason } : {}),
      });
    const success = ownRuns.find(
      (row) =>
        DemoDetailsKinds.has(row.kind) && (row.status === RunStatus.Completed || row.status === RunStatus.Partial),
    );
    if (host.lastRefusal && (!success || host.lastRefusal.at > runAt(success)))
      attention.push({
        kind: 'refusal',
        severity: 'danger',
        at: host.lastRefusal.at,
        reason: host.lastRefusal.outcome,
      });
    const week = Date.now() - DaysPerWeek * MillisecondsPerDay;
    const flagged = ownRuns.filter((row) => needsAttention(row) && new Date(runAt(row)).getTime() >= week);
    if (flagged.length)
      attention.push({ kind: 'runsNeedAttention', severity: 'warning', count: flagged.length, at: runAt(flagged[0]!) });
    const ordered = attention
      .map((row, index) => ({ row, index }))
      .sort(
        (a, b) =>
          SeverityOrder[a.row.severity] - SeverityOrder[b.row.severity] ||
          (b.row.at ?? '').localeCompare(a.row.at ?? '') ||
          a.index - b.index,
      )
      .map(({ row }) => row);

    const since = Date.now() - HeatmapWindowDays * MillisecondsPerDay;
    const days = new Map<
      string,
      { runs: Partial<Record<(typeof StageKinds)[number], number>>; failed: number; newPosts: number }
    >();
    const dayOf = (value: string) => {
      const key = new Date(value).toISOString().slice(0, IsoDateLength);
      let entry = days.get(key);
      if (!entry) days.set(key, (entry = { runs: {}, failed: 0, newPosts: 0 }));
      return entry;
    };
    for (const row of ownRuns) {
      if (!row.finishedAtUtc || new Date(row.finishedAtUtc).getTime() < since) continue;
      const entry = dayOf(row.finishedAtUtc);
      const kind = StageKinds.find((stage) => stage === row.kind);
      if (kind) entry.runs[kind] = (entry.runs[kind] ?? 0) + 1;
      if (row.status === RunStatus.Failed) entry.failed += 1;
    }
    for (const row of posts)
      if (
        own.some((pipeline) => pipeline.id === row.pipelineId) &&
        new Date(row.post.firstSeenAtUtc).getTime() >= since
      )
        dayOf(row.post.firstSeenAtUtc).newPosts += 1;
    for (const [day, count] of pastNewPosts.get(source.id) ?? [])
      if (new Date(`${day}T00:00:00Z`).getTime() >= since) dayOf(`${day}T00:00:00Z`).newPosts += count;

    return {
      postSourceId: source.id,
      sections,
      attention: ordered,
      days: [...days.entries()].sort(([a], [b]) => a.localeCompare(b)).map(([day, entry]) => ({ day, ...entry })),
    };
  };

  const postSourcePosts = (itemId: string) =>
    posts
      .filter((row) => pipelines.some((pipeline) => pipeline.id === row.pipelineId && pipeline.postSourceId === itemId))
      .map(({ post: row, pipelineId, startsAt, endsAt, goneAt }) => ({
        postId: row.id,
        title: row.base.title,
        kind: row.base.kind ?? PostKind.Other,
        state: row.state,
        revision: row.revision,
        firstSeenAt: row.firstSeenAtUtc,
        lastChangedAt: row.lastChangedAtUtc,
        pipelineId,
        ...(startsAt ? { startsAt } : {}),
        ...(endsAt ? { endsAt } : {}),
        ...(row.base.postedAt ? { postedAt: row.base.postedAt.value } : {}),
        ...(row.base.language ? { language: row.base.language.code } : {}),
        venue: row.base.location?.mentions.find((mention) => mention.kind === MentionKind.Venue)?.text,
        city: row.base.location?.mentions.find((mention) => mention.kind === MentionKind.City)?.text,
        url: row.links[0]?.url,
        imageUrl: row.base.media?.find((item) => item.kind === MediaKind.Image)?.url,
        imageUrls: row.base.media?.filter((item) => item.kind === MediaKind.Image).map((item) => item.url),
        text: row.base.text,
        goneAt,
      }));

  /** The general filter facts of a source's post: what `type`, `section`, `language` and `availability` read. */
  interface FilterRow {
    postId: string;
    title: string;
    text: string;
    type: string;
    section?: string;
    language?: string;
    availability: 'live' | 'gone';
    postedAt?: string;
    firstSeenAt: string;
    goneAt?: string;
  }
  const filterRowOf = (post: ReturnType<typeof postSourcePosts>[number]): FilterRow => ({
    postId: post.postId,
    title: post.title ?? '',
    text: post.text ?? '',
    type: post.kind,
    section: post.pipelineId,
    language: post.language,
    availability: post.state === PostState.Gone ? 'gone' : 'live',
    postedAt: post.postedAt,
    firstSeenAt: post.firstSeenAt,
    goneAt: post.goneAt,
  });
  /** One value list for both tabs, in a fixed order; a kind outside it follows. */
  const typeLabels: Readonly<Record<string, string>> = {
    event: 'Event',
    listing: 'Listing',
    news: 'News',
    article: 'Article',
    post: 'Post',
  };
  const languageLabel = (code: string) => {
    try {
      return new Intl.DisplayNames(['en'], { type: 'language' }).of(code) ?? code;
    } catch {
      return code;
    }
  };

  /**
   * The contract's general query over synthetic rows: search over title and text, OR within a key and AND across keys,
   * the three sorts, and facets that count the search and every selection but their own, zero counts kept.
   */
  function filterQuery<Item>(
    postSourceId: string,
    entries: readonly { row: FilterRow; item: Item }[],
    query: PostSourcePostQuery,
  ) {
    const search = query.search?.trim().toLowerCase().slice(0, SearchMaxLength) ?? '';
    const known = ['type', 'section', 'language', 'availability'] as const;
    const chosen = Object.entries(query.filters ?? {}).filter(
      (entry): entry is [string, readonly string[]] => Array.isArray(entry[1]) && entry[1].length > 0,
    );
    const ignored = chosen.map(([key]) => key).filter((key) => !(known as readonly string[]).includes(key));
    const active = chosen.filter(([key]) => (known as readonly string[]).includes(key));
    const valueOf = (row: FilterRow, key: string) =>
      key === PostSourcePostFilterKey.Type
        ? row.type
        : key === PostSourcePostFilterKey.Section
          ? row.section
          : key === PostSourcePostFilterKey.Language
            ? row.language
            : row.availability;
    const searched = entries.filter(
      ({ row }) =>
        (!query.postId || row.postId === query.postId) &&
        (search === '' || `${row.title}\n${row.text}`.toLowerCase().includes(search)),
    );
    const passes = (row: FilterRow, skip?: string) =>
      active.every(([key, values]) => key === skip || values.includes(valueOf(row, key) ?? ''));
    const hits = searched.filter(({ row }) => passes(row));
    const time = (value?: string) => (value ? Date.parse(value) : NaN);
    const posted = (row: FilterRow) => {
      const at = time(row.postedAt);
      return Number.isFinite(at) ? at : time(row.firstSeenAt);
    };
    const sort = query.sort ?? 'posted';
    hits.sort(({ row: a }, { row: b }) => {
      if (sort === PostSourcePostSort.Collected) return time(b.firstSeenAt) - time(a.firstSeenAt);
      if (sort === PostSourcePostSort.Deleted) {
        const goneA = a.availability === PostState.Gone ? time(a.goneAt) || 0 : -Infinity;
        const goneB = b.availability === PostState.Gone ? time(b.goneAt) || 0 : -Infinity;
        if (goneA !== goneB) return goneB > goneA ? 1 : -1;
      }
      return posted(b) - posted(a);
    });
    const rows = entries.map(({ row }) => row);
    const selectedOf = (key: string) => active.find(([chosenKey]) => chosenKey === key)?.[1] ?? [];
    const withSelected = (key: string, options: { value: string; label: string }[]) => [
      ...options,
      ...selectedOf(key)
        .filter((value) => !options.some((option) => option.value === value))
        .map((value) => ({ value, label: value })),
    ];
    const optionsOf: Record<(typeof known)[number], { value: string; label: string }[]> = {
      type: [
        ...Object.entries(typeLabels).map(([value, label]) => ({ value, label })),
        ...[...new Set(rows.map((row) => row.type))]
          .filter((value) => !(value in typeLabels))
          .map((value) => ({ value, label: value })),
      ],
      section: pipelines
        .filter((pipeline) => pipeline.postSourceId === postSourceId)
        .map((pipeline) => ({ value: pipeline.id, label: pipeline.name ?? 'Section' })),
      language: [...new Set(rows.flatMap((row) => (row.language ? [row.language] : [])))]
        .sort()
        .map((value) => ({ value, label: languageLabel(value) })),
      availability: [
        { value: 'live', label: 'Live' },
        { value: 'gone', label: 'Gone' },
      ],
    };
    const offset = Number(query.cursor ?? 0);
    const limit = query.limit ?? DefaultPageLimit;
    const end = offset + limit;
    return {
      items: hits.slice(offset, end).map(({ item }) => item),
      nextCursor: end < hits.length ? String(end) : null,
      matched: hits.length,
      total: entries.length,
      ignored,
      defaultPageSize: 30,
      maxPageSize: 90,
      facets: known.map((key) => ({
        key,
        options: withSelected(key, optionsOf[key]).map((option) => ({
          ...option,
          count: searched.filter(({ row }) => valueOf(row, key) === option.value && passes(row, key)).length,
        })),
      })),
    };
  }

  function queryPosts(postSourceId: string, query: PostSourcePostQuery) {
    return filterQuery(
      postSourceId,
      postSourcePosts(postSourceId).map((post) => {
        const item: Partial<typeof post> = { ...post };
        delete item.text;
        delete item.goneAt;
        return { row: filterRowOf(post), item: item as PostSourcePostModel };
      }),
      query,
    );
  }

  /** The processed posts under the same general query; each reads its filter facts from its saved post. */
  function queryProcessed(postSourceId: string, query: PostSourcePostQuery) {
    const saved = postSourcePosts(postSourceId);
    const rowsById = new Map(saved.map((post) => [post.postId, filterRowOf(post)]));
    const processed = demoProcessedPage(saved, new URLSearchParams({ limit: String(saved.length + 1) })).items;
    return filterQuery(
      postSourceId,
      processed.flatMap((item) => {
        const row = rowsById.get(item.postId);
        return row ? [{ row, item }] : [];
      }),
      query,
    );
  }

  /** The AI's synthetic reading of Afisha.uz and the subjects it found, built on first use. */
  let subjects: ReturnType<typeof demoSubjects> | undefined;
  const subjectsOf = () => (subjects ??= demoSubjects(afisha.id, postSourcePosts(afisha.id), fixed));

  /** Every media size the policy can hold, in the order Media lists them. */
  const imagePresets: readonly PostSourceImagePreset[] = ['s1', 's2', 's3', 's4', 's5'];
  /** The demo's media policy, held in memory as the real API holds it in settings: Media reads and saves it. */
  let imagePolicy: PostSourceImagePolicy = { postPresets: ['s1', 's3', 's5'], filesConfigured: true };

  const reply = (data: unknown) => Response.json({ data });
  const missing = () => Response.json({ title: 'Not found in this demo workspace' }, { status: 404 });
  /** The service's 400 for a request it refuses, as its problem details word it. */
  const invalid = (detail: string) =>
    Response.json(
      { status: 400, detail, code: 'Validation' },
      { status: 400, headers: { 'content-type': 'application/problem+json' } },
    );
  const transport: typeof globalThis.fetch = async (input, init) => {
    const request = input instanceof Request ? input : null;
    const url = new URL(request?.url ?? String(input), 'https://demo.scfd.example.test');
    if (init?.signal?.aborted || request?.signal.aborted) throw new DOMException('Aborted', 'AbortError');
    const method = init?.method ?? request?.method ?? DemoHttpMethod.Get;
    const body = JSON.parse(typeof init?.body === 'string' ? init.body : '{}') as Record<string, unknown>;
    const path = url.pathname.split('/').filter(Boolean);
    const resource = path[1];
    const itemId = path[2];
    if (path[0] !== DemoSegment.Api) return missing();
    if (method === DemoHttpMethod.Get) {
      if (resource === DemoResource.Tenants) return reply(tenants);
      if (resource === DemoResource.Settings && itemId === DemoItem.PostSourceImages) return reply(imagePolicy);
      if (resource === DemoResource.PostSources && itemId === DemoItem.Catalog) return reply(catalogRows.map(entryOf));
      if (resource === DemoResource.PostSources && itemId === DemoItem.Overview)
        return reply(sources.filter((source) => source.turnedOn).map(overviewOf));
      if (resource === DemoResource.PostPublishers && !itemId) return reply(publishers);
      if (resource === DemoResource.PostSources && itemId && path[3] === DemoSegment.Posts)
        return reply(
          postSourcePosts(itemId).slice(0, Number(url.searchParams.get('limit') ?? DefaultPostSourcePostsLimit)),
        );
      if (resource === DemoResource.PostSources && itemId && path[3] === DemoSegment.Processed && path[4]) {
        const details = demoProcessedPost(postSourcePosts(itemId), path[4]);
        return details ? reply(details) : missing();
      }
      if (resource === DemoResource.PostSources && itemId && path[3] === DemoSegment.Runs)
        return postSourceRuns(itemId, url.searchParams);
      if (resource === DemoResource.PostSources && itemId && path[3] === DemoSegment.Summary) {
        const source = sources.find((row) => row.id === itemId);
        return source ? reply(summaryOf(source)) : missing();
      }
      if (resource === DemoResource.Subjects) {
        const data = subjectsOf();
        if (itemId === DemoItem.Calendar) return reply(data.calendar(url.searchParams));
        if (itemId === DemoItem.Events)
          return reply({ data: [], next: url.searchParams.get('cursor') ?? '0', hasMore: false });
        if (itemId && path[3] === DemoSegment.Posts) {
          const page = data.posts(itemId, url.searchParams);
          return page ? reply(page) : missing();
        }
        if (itemId) {
          const subject = data.get(itemId);
          return subject ? reply(subject) : missing();
        }
        return reply(data.search(url.searchParams));
      }
      if (resource === DemoResource.PostSources && itemId && path[3] === DemoSegment.Capabilities) {
        const demo = demoOf(itemId);
        return demo
          ? reply({
              postSourceId: itemId,
              adapterKey: `demo-${demo.publisher.toLowerCase().replace(NonWordRuns, '-')}`,
              supportsPathScope: true,
              workKinds: ['capture', 'postPreviewCapture', 'refresh', 'check'],
              configuration: {
                displayName: demo.publisher,
                readiness: PostSourceReadiness.Ready,
                message: 'This in-memory demo never executes a real collection.',
                postView: { showPhotos: true, showSourceText: demo.publisher === 'Afisha' },
                scopeSchema: {
                  schema: PostSourceScopeSchemaId,
                  type: 'object',
                  sections: demo.sections.map((section) => ({
                    label: section.label,
                    url: sectionUrl(demo, section.path),
                  })),
                },
              },
            })
          : missing();
      }
      if (resource === DemoResource.PostSources) return reply(sources);
      if (resource === DemoResource.Pipelines && itemId && path[3] === DemoSegment.Stages) {
        const pipeline = pipelines.find((row) => row.id === itemId);
        if (!pipeline) return missing();
        return reply(
          (['postPreviewCapture', 'postFollowUpCapture', 'postContentProcessing'] as const).map((kind) => {
            const schedule = pipeline.schedules.find((row) => row.kind === kind);
            const operations = {
              postPreviewCapture: ['fetch', 'parse-response', 'paginate', 'save-discoveries'],
              postFollowUpCapture: ['fetch', 'parse-response', 'normalize-capture', 'save-capture'],
              postContentProcessing: ['load-capture', 'deserialize-capture', 'process-capture', 'save-result'],
            };
            return {
              kind,
              available: pipeline.state === PipelineState.Active,
              schedule,
              options:
                schedule?.stage ??
                {
                  postPreviewCapture: { batchSize: 5, walk: 'new' as const },
                  postFollowUpCapture: { batchSize: 20, gapMs: 250, parallel: 4 },
                  postContentProcessing: { batchSize: 20 },
                }[kind],
              operationKeys: operations[kind],
              ...(kind === WorkKind.PostFollowUpCapture ? backlogOf(pipeline.id) : {}),
              ...(kind === WorkKind.PostContentProcessing
                ? {
                    processorKeys: ['saved-reading@1', 'rental-terms@1'],
                    processorLabels: { 'saved-reading@1': 'Saved reading', 'rental-terms@1': 'Rental terms' },
                  }
                : {}),
              ...(kind === WorkKind.PostPreviewCapture && pipeline.scope.url
                ? { catalog: { label: 'Source catalog', url: pipeline.scope.url } }
                : {}),
              runs: runs.filter((run) => run.pipelineId === itemId && run.kind === kind),
            };
          }),
        );
      }
      if (resource === DemoResource.Pipelines && itemId && path[3] === DemoSegment.Discoveries)
        return pipelines.some((pipeline) => pipeline.id === itemId) ? reply([]) : missing();
      if (resource === DemoResource.Pipelines) return reply(pipelines);
      if (resource === DemoResource.Posts && itemId && path[3] === DemoSegment.Revisions)
        return reply(revisions.get(itemId) ?? []);
      if (resource === DemoResource.Posts && itemId) {
        const row = posts.find((item) => item.post.id === itemId);
        return row ? reply(row.post) : missing();
      }
      if (resource === DemoResource.Posts) return reply(posts.map((row) => row.post));
      if (resource === DemoResource.Hosts) return reply([]);
      if (resource === DemoResource.Runs) {
        if (itemId) {
          const row = runs.find((run) => run.id === itemId);
          return row ? reply(path[3] === DemoSegment.Audit ? [] : row) : missing();
        }
        const visible = runs.filter((row) => row.pipelineId === url.searchParams.get('pipelineId'));
        for (const row of visible) {
          if (!['queued', 'running'].includes(row.status) || heldRuns.has(row.id)) continue;
          const stage = (stages.get(row.id) ?? 0) + 1;
          stages.set(row.id, stage);
          Object.assign(
            row,
            stage === 1
              ? { status: 'running', startedAtUtc: now() }
              : { status: 'completed', finishedAtUtc: now(), captured: 0, discovered: 12, unchanged: 12, pages: 2 },
          );
        }
        const limit = Number(url.searchParams.get('limit') ?? DefaultEventsLimit);
        const before = url.searchParams.get('before');
        visible.sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || b.id.localeCompare(a.id));
        const cursor = before ? visible.findIndex((run) => run.id === before) : -1;
        return reply(visible.slice(cursor + 1, cursor + 1 + limit));
      }
      if (resource === DemoResource.Subscriptions && itemId && path[3] === DemoSegment.Events) {
        if (!subscriptions.some((row) => row.id === itemId)) return missing();
        const cursor = Number(url.searchParams.get('cursor') ?? 0);
        return reply({
          data: events.filter((event) => Number(event.cursor) > cursor),
          next: String(events.length),
          hasMore: false,
        });
      }
      if (resource === DemoResource.Subscriptions) return reply(subscriptions);
    }
    if (
      method === DemoHttpMethod.Post &&
      resource === DemoResource.PostSources &&
      itemId &&
      path[3] === DemoSegment.Posts &&
      path[4] === DemoSegment.Query
    )
      return demoOf(itemId) ? reply(queryPosts(itemId, body)) : missing();
    if (
      method === DemoHttpMethod.Post &&
      resource === DemoResource.PostSources &&
      itemId &&
      path[3] === DemoSegment.Processed &&
      path[4] === DemoSegment.Query
    )
      return demoOf(itemId) ? reply(queryProcessed(itemId, body)) : missing();
    if (method === DemoHttpMethod.Post && resource === DemoResource.PostPublishers && !itemId) {
      const name = String(body.name ?? '').trim();
      const key = String(body.key ?? '')
        .trim()
        .toLowerCase();
      if (!key) return invalid('A publisher needs a key.');
      if (key.length > PostPublisherKeyMaxLength || !PostPublisherKeyPattern.test(key))
        return invalid(
          `The key must be 1–${PostPublisherKeyMaxLength} lowercase letters, digits and single inner underscores.`,
        );
      // A taken key or name answers its holder unchanged, the key's holder first.
      const existing =
        publishers.find((publisher) => publisher.key === key) ??
        publishers.find((publisher) => publisher.name.toLowerCase() === name.toLowerCase());
      if (existing) return reply(existing);
      const row: PostPublisherModel = {
        id: id(),
        key,
        name,
        description: body.description ? String(body.description) : null,
        ...declaredAt(now()),
      };
      publishers.push(row);
      return reply(row);
    }
    if (method === DemoHttpMethod.Put && resource === DemoResource.Settings && itemId === DemoItem.PostSourceImages) {
      const asked = Array.isArray(body.postPresets) ? (body.postPresets as unknown[]) : [];
      imagePolicy = { ...imagePolicy, postPresets: imagePresets.filter((preset) => asked.includes(preset)) };
      return reply(imagePolicy);
    }
    if (
      method === DemoHttpMethod.Put &&
      resource === DemoResource.PostSources &&
      itemId === DemoItem.Catalog &&
      path[3]
    ) {
      const key = decodeURIComponent(path[3]);
      const row = catalogRows.find((entry) => entry.key === key);
      return row ? reply(entryOf(switchCatalogEntry(row, body.turnedOn === true))) : missing();
    }
    if (
      method === DemoHttpMethod.Put &&
      resource === DemoResource.PostSources &&
      itemId &&
      path[3] === DemoSegment.Reading
    ) {
      const host = health.get(itemId);
      if (!host) return missing();
      const next = { ...host, minDelayMs: Number(body.minDelayMs) };
      health.set(itemId, next);
      return reply(next);
    }
    if (method === DemoHttpMethod.Put && resource === DemoResource.PostSources && itemId) {
      const index = sources.findIndex((row) => row.id === itemId);
      if (index < 0) return missing();
      const current = { ...sources[index]! } as { -readonly [K in keyof PostSourceModel]: PostSourceModel[K] };
      if (typeof body.name === 'string' && body.name.trim()) current.name = body.name.trim();
      if (typeof body.postPublisherId === 'string') current.postPublisherId = body.postPublisherId;
      if (typeof body.paused === 'boolean') {
        current.state = body.paused ? 'paused' : 'active';
        current.stateSinceUtc = now();
      }
      sources[index] = current;
      return reply(current);
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Tenants) {
      const row = { id: id(), slug: String(body.slug), name: String(body.name), state: 'active', createdAtUtc: now() };
      tenants.push(row);
      return reply(row);
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Pipelines && !itemId) {
      const row: PipelineModel = {
        id: id(),
        postSourceId: String(body.postSourceId),
        ...(typeof body.name === 'string' ? { name: body.name } : {}),
        state: 'active',
        pinned: true,
        ai: 'off',
        scopeKey: String((body.scope as { url?: string } | undefined)?.url ?? '*'),
        scope: { parameters: {}, ...(body.scope as Partial<PipelineModel['scope']>) },
        limits: { maxPages: 5 },
        steps: {},
        schedules: ((body.schedules as Omit<ScheduleModel, 'id'>[] | undefined) ?? []).map((row) => ({
          ...row,
          id: id(),
        })),
        createdAtUtc: now(),
      };
      pipelines.push(row);
      return reply(row);
    }
    if (resource === DemoResource.Pipelines && itemId) {
      const index = pipelines.findIndex((row) => row.id === itemId);
      if (index < 0) return missing();
      if (method === DemoHttpMethod.Put && path[3] === DemoSegment.Stages) {
        const current = pipelines[index]!;
        const schedule = body as Omit<ScheduleModel, 'id'>;
        const prior = current.schedules.find((row) => row.kind === schedule.kind);
        const disabled = schedule.stage?.disabled ?? prior?.stage?.disabled;
        pipelines[index] = {
          ...current,
          schedules: [
            ...current.schedules.filter((row) => row.kind !== schedule.kind),
            {
              ...schedule,
              id: prior?.id ?? id(),
              ...(schedule.stage && disabled !== undefined ? { stage: { ...schedule.stage, disabled } } : {}),
            },
          ],
        };
        return reply(true);
      }
      if (method === DemoHttpMethod.Put) {
        const limits = body.limits as { maxPages?: number } | undefined;
        pipelines[index] = {
          ...pipelines[index]!,
          ...(typeof body.name === 'string' ? { name: body.name } : {}),
          scope: body.scope as PipelineModel['scope'],
          schedules: ((body.schedules as Omit<ScheduleModel, 'id'>[] | undefined) ?? []).map((row) => ({
            ...row,
            id: id(),
          })),
          ...(limits?.maxPages ? { limits: { ...pipelines[index]!.limits, maxPages: limits.maxPages } } : {}),
        };
        return reply(pipelines[index]);
      }
      if (method === DemoHttpMethod.Post && path[3] === DemoSegment.Pause) {
        const current = { ...pipelines[index]! };
        delete current.pauseReason;
        pipelines[index] = body.paused
          ? { ...current, state: 'paused', pauseReason: 'operator' }
          : { ...current, state: 'active' };
        return reply(pipelines[index]);
      }
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Runs && !itemId) {
      const pipeline = pipelines.find((row) => row.id === body.pipelineId);
      if (!pipeline) return missing();
      if (sources.find((row) => row.id === pipeline.postSourceId)?.state !== PostSourceState.Active)
        return Response.json({ title: 'Enable this source first' }, { status: 409 });
      if (pipeline.state !== PipelineState.Active)
        return Response.json({ title: 'Turn this section on first' }, { status: 409 });
      if (pipeline.schedules.some((row) => row.kind === body.kind && row.stage?.disabled))
        return Response.json({ title: 'This stage is disabled.' }, { status: 409 });
      const row: RunModel = {
        id: id(),
        pipelineId: pipeline.id,
        kind: (body.kind ?? 'capture') as RunModel['kind'],
        trigger: 'manual',
        status: 'queued',
        queuedAtUtc: now(),
        captured: 0,
        unchanged: 0,
        discovered: 0,
        failed: 0,
        pages: 0,
        requests: 0,
        bytes: 0,
      };
      runs.unshift(row);
      return reply(row);
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Runs && itemId && path[3] === DemoSegment.Cancel) {
      const row = runs.find((item) => item.id === itemId);
      if (!row) return missing();
      Object.assign(row, { status: 'cancelled', finishedAtUtc: now() });
      return reply(row);
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Subscriptions) {
      const row = { ...body, id: id(), mode: 'pull', state: 'active', context: {}, createdAtUtc: now() };
      subscriptions.push(row);
      return reply(row);
    }
    return missing();
  };
  const client = createScfdClient({ fetch: transport });
  delete client.listPostProcessing;
  return client;
}
