import { createScfdClient, type ScfdClient } from '@wod-sdk-beta/fe-scfd/kit';
import {
  type CatalogHost,
  type CatalogType,
  type CatalogContentSourceModel,
  type PipelineModel,
  type PostModel,
  type PostProcessingModel,
  type PostRevisionModel,
  type RunModel,
  type ScheduleModel,
  type ContentSourceAttentionModel,
  type ContentSourceReadMethod,
  type PlatformInstanceType,
  type ContentPublisherDto,
  type ContentSourceHealthModel,
  type ContentSourceImagePolicyModel,
  type ContentSourceImagePreset,
  type ContentSourceModel,
  type ContentSourceOverviewModel,
  type ContentSourcePostModel,
  type ContentSourcePostQuery,
  type ContentSourceSectionModel,
  type ContentSourceStageSummaryModel,
  type ContentSourceSummaryModel,
  type ContentSourceSummarySectionModel,
  type SubscriptionModel,
  PostStatus,
  ScheduleModeType,
  ContentSourcePostSortType,
  WorkType,
  ContentSourceStatus,
  PipelineStatus,
  SubscriptionStatus,
  SubscriptionType,
  CatalogStatus,
  FetchOutcomeType,
  RunReasonType,
  ContentSourcePostFilterKey,
  LocationType,
  MediaType,
  PostType,
  RunSectionStatus,
  RunStatus,
  DiscoveryStatus,
  ContentSourceReadinessType,
} from '@wod-sdk-beta/fe-scfd/contracts';
import {
  ContentPublisherKeyMaxLength,
  ContentSourceRunLimits,
  ContentSourceScopeSchemaId,
} from '@wod-sdk-beta/fe-scfd/contracts';
import { DemoPostTitle, demoSubjects, demoProcessedCount, demoProcessedPage, demoProcessedPost } from './DemoAiData';
import { demoCursorOf, demoDeliveryLog, readDemoCursor, withDemoLag, type DemoReader } from './DemoDelivery';
import { demoDiscoveries, demoDiscoveriesPage } from './DemoDiscoveries';
import { pageTokenOf, readPageToken } from './DemoPageToken';
import { DemoResource, DemoItem, DemoSegment, DemoHttpMethod } from './DemoRoute';
import { createDemoRunFeed } from './DemoRunFeed';
import { demoAttemptsOf, demoOperationKeys, demoRunMs, DemoStepMs, demoStepsOf } from './DemoRunSteps';
import { demoFieldProblem, demoProblem } from './DemoProblem';
import {
  DemoProcessors,
  DemoStageLimits,
  hasPathsConflict,
  pipelineScheduleErrors,
  scheduleErrors,
  secondsOf,
  type DemoScheduleDeclaration,
} from './DemoScheduleRules';
import { createDemoSay, DemoPostTypes, type DemoTextKey, type DemoTexts } from './DemoTexts';

/** Milliseconds in one day. @internal */
const MillisecondsPerDay = 86_400_000;

/** Days in one week. @internal */
const DaysPerWeek = 7;

/** The days the demo calendar heatmap reaches back (days). @internal */
const HeatmapWindowDays = 371;

/** The characters of an ISO date (`2026-11-21`). @internal */
const IsoDateLength = 10;

/** The longest search text the demo reads (characters). @internal */
const SearchMaxLength = 200;

/** The demo page size when a query names none (posts). @internal */
const DefaultPageLimit = 30;

/** The demo source posts read when the url names no limit (posts). @internal */
const DefaultContentSourcePostsLimit = 200;

/** The demo runs of each pipeline read when the url names no limit (runs). @internal */
const DefaultRunsLimit = 50;

/** Every run of characters that are not word characters. @internal */
const NonWordRuns = /\W+/g;

/** A Cyrillic letter. @internal */
const CyrillicScript = /\p{Script=Cyrillic}/u;

/** The words of a section's label. @internal */
type DemoSectionLabel = Extract<DemoTextKey, `label.sections.${string}` | `demo.sections.${string}`>;

/** The words of a publisher's line. @internal */
type DemoPublisherLine = Extract<DemoTextKey, `demo.publishers.${string}`>;

/** A publisher as the demo stores it; the reply says its line. @internal */
type DemoPublisher = Omit<ContentPublisherDto, 'description'> & { readonly description: DemoPublisherLine };

/** A host's health as the demo stores it; the reply says why the host last refused. @internal */
type DemoHealth = Omit<ContentSourceHealthModel, 'lastRefusal'> & {
  readonly lastRefusal?: Omit<NonNullable<ContentSourceHealthModel['lastRefusal']>, 'message'> & {
    readonly message: DemoTextKey;
  };
};

/** One synthetic source: its publisher, where and how it is read, its sections and its earlier daily posts. */
interface DemoContentSource {
  readonly name: string;
  readonly platformInstanceType: PlatformInstanceType;
  readonly url: string;
  readonly readMethod: ContentSourceReadMethod;
  readonly publisher: string;
  /** Each section with its default name, which a pipeline's own name keeps, and the words of its label. */
  readonly sections: readonly { readonly name: string; readonly label: DemoSectionLabel; readonly path: string }[];
  /** New posts on each of the 13 days before today, oldest first. */
  readonly history?: readonly number[];
  /** This demo host has not loaded the package that reads it: its old posts and runs stay, and nothing runs. */
  readonly isUnloaded?: boolean;
}

/** A tenant slug the service accepts, at most `TenantSlugMaxLength` characters. @internal */
const TenantSlug = /^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$/;
/** @internal */
const TenantSlugMaxLength = 63;

/** An id in a demo path, as against a name. @internal */
const DemoIdPattern = /^[0-9a-f]{8}-/;

/** Tashkent's hours ahead of UTC, all year; the demo's calendar schedules use it. @internal */
const TashkentUtcOffsetHours = 5;

/** Twelve sources of seven publishers, all turned on; Kultura.uz's entry is off, Craft fair site's package absent. */
const DemoContentSources: readonly DemoContentSource[] = [
  {
    name: 'Afisha.uz',
    platformInstanceType: 'other',
    url: 'https://www.afisha.uz/',
    readMethod: 'page',
    publisher: 'Afisha',
    sections: [
      { name: 'Fashion', label: 'label.sections.fashion', path: '/ru/fashion' },
      { name: 'Exhibitions', label: 'label.sections.exhibitions', path: '/ru/exhibitions' },
      { name: 'Concerts', label: 'label.sections.concerts', path: '/ru/concerts' },
      { name: 'Theatre', label: 'demo.sections.theatre', path: '/ru/theatre' },
      { name: 'Festivals', label: 'demo.sections.festivals', path: '/ru/festivals' },
      { name: 'For children', label: 'demo.sections.children', path: '/ru/kids' },
    ],
    history: [0, 2, 0, 1, 3, 0, 0, 4, 1, 0, 2, 0, 5],
  },
  {
    name: 'Afisha Telegram',
    platformInstanceType: 'telegram',
    url: 'https://t.me/afisha_uz',
    readMethod: 'page',
    publisher: 'Afisha',
    sections: [],
  },
  {
    name: 'Afisha Instagram',
    platformInstanceType: 'instagram',
    url: 'https://www.instagram.com/afisha.uz/',
    readMethod: 'api',
    publisher: 'Afisha',
    sections: [],
  },
  {
    name: 'Anons.uz',
    platformInstanceType: 'other',
    url: 'https://anons.uz/',
    readMethod: 'page',
    publisher: 'Anons',
    sections: [
      { name: 'Concerts', label: 'label.sections.concerts', path: '/concerts' },
      { name: 'Exhibitions', label: 'label.sections.exhibitions', path: '/exhibitions' },
    ],
  },
  {
    name: 'Anons Telegram',
    platformInstanceType: 'telegram',
    url: 'https://t.me/anonsuz',
    readMethod: 'page',
    publisher: 'Anons',
    sections: [],
  },
  {
    name: 'uzexpocentre.uz',
    platformInstanceType: 'other',
    url: 'https://uzexpocentre.uz/',
    readMethod: 'page',
    publisher: 'Uzexpocentre',
    sections: [{ name: 'Exhibitions', label: 'label.sections.exhibitions', path: '/en/exhibitions' }],
  },
  {
    name: 'Craft fair site',
    platformInstanceType: 'other',
    url: 'https://craftfair.uz/',
    readMethod: 'page',
    publisher: 'Craft fair',
    sections: [],
    isUnloaded: true,
  },
  {
    name: 'Craft fair Instagram',
    platformInstanceType: 'instagram',
    url: 'https://www.instagram.com/craftfair.uz/',
    readMethod: 'api',
    publisher: 'Craft fair',
    sections: [],
  },
  {
    name: 'Teplo · branch 1',
    platformInstanceType: 'other',
    url: 'https://teplo.uz/chilonzor',
    readMethod: 'page',
    publisher: 'Teplo',
    sections: [],
  },
  {
    name: 'Teplo · branch 2',
    platformInstanceType: 'other',
    url: 'https://teplo.uz/yunusobod',
    readMethod: 'page',
    publisher: 'Teplo',
    sections: [],
  },
  {
    name: 'caex.uz',
    platformInstanceType: 'other',
    url: 'https://caex.uz/',
    readMethod: 'page',
    publisher: 'CAEx',
    sections: [{ name: 'Calendar', label: 'demo.sections.calendar', path: '/calendar' }],
  },
  {
    name: 'olx.uz',
    platformInstanceType: 'other',
    url: 'https://olx.uz/',
    readMethod: 'page',
    publisher: 'OLX',
    sections: [
      { name: 'Events', label: 'label.sections.events', path: '/events' },
      { name: 'Rentals', label: 'demo.sections.rentals', path: '/rentals' },
    ],
  },
  {
    name: 'Kultura.uz',
    platformInstanceType: 'other',
    url: 'https://kultura.uz/',
    readMethod: 'page',
    publisher: 'Kultura',
    sections: [{ name: 'Events', label: 'label.sections.events', path: '/events' }],
  },
];

/** The catalog entry each publisher's sources belong to, and what the entry collects. */
const DemoCatalogOf: Readonly<Record<string, { key: string; kind: CatalogType }>> = {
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
  readonly description: DemoPublisherLine;
  readonly type: CatalogType;
  readonly hosts: readonly CatalogHost[];
  readonly channels: number;
}[] = [
  {
    key: 'ocharo.city_philharmonic',
    name: 'City Philharmonic',
    description: 'demo.publishers.city_philharmonic',
    type: 'events',
    hosts: [{ platformInstanceType: 'other', url: 'https://city-philharmonic.example/' }],
    channels: 2,
  },
  {
    key: 'ocharo.opera_theatre',
    name: 'Opera and Ballet Theatre',
    description: 'demo.publishers.opera_theatre',
    type: 'events',
    hosts: [
      { platformInstanceType: 'other', url: 'https://opera-theatre.example/' },
      { platformInstanceType: 'telegram', url: 'https://t.me/operatheatre_uz' },
    ],
    channels: 3,
  },
  {
    key: 'ocharo.kassa_tickets',
    name: 'Kassa Tickets',
    description: 'demo.publishers.kassa_tickets',
    type: 'events',
    hosts: [{ platformInstanceType: 'other', url: 'https://kassa.example/' }],
    channels: 4,
  },
  {
    key: 'marketplace.birbir_uz',
    name: 'BirBir',
    description: 'demo.publishers.classified',
    type: 'listings',
    hosts: [{ platformInstanceType: 'other', url: 'https://birbir.uz/' }],
    channels: 3,
  },
  {
    key: 'marketplace.domtut_uz',
    name: 'Domtut',
    description: 'demo.publishers.domtut',
    type: 'listings',
    hosts: [{ platformInstanceType: 'other', url: 'https://domtut.uz/' }],
    channels: 2,
  },
];

/** A seed publisher's key, its name in snake_case. */
const demoKeyOf = (name: string): string =>
  name
    .normalize('NFKD')
    .toLowerCase()
    .replace(/[\u0300-\u036f\u02bb\u02bc\u2018\u2019'`]/g, '')
    .replace(/[^a-z0-9]+/g, '_')
    .replace(/^_+|_+$/g, '')
    .slice(0, ContentPublisherKeyMaxLength)
    .replace(/_+$/, '');

/** Numbers a seed publisher's key past the ones other publishers hold. */
const freeDemoKey = (key: string, taken: readonly string[]): string => {
  let candidate = key;
  for (let ordinal = 2; taken.includes(candidate); ordinal++)
    candidate = `${key.slice(0, 63 - String(ordinal).length).replace(/_+$/, '')}_${ordinal}`;
  return candidate;
};

/** Each publisher's line on its tile. */
const DemoPublishers: readonly { readonly name: string; readonly description: DemoPublisherLine }[] = [
  { name: 'Afisha', description: 'demo.publishers.afisha' },
  { name: 'Anons', description: 'demo.publishers.anons' },
  { name: 'Uzexpocentre', description: 'demo.publishers.venue' },
  { name: 'Craft fair', description: 'demo.publishers.craft_fair' },
  { name: 'Teplo', description: 'demo.publishers.teplo' },
  { name: 'CAEx', description: 'demo.publishers.venue' },
  { name: 'OLX', description: 'demo.publishers.classified' },
  { name: 'Kultura', description: 'demo.publishers.kultura' },
];

/** The days a source's overview counts new posts for, as the service's `PostQueryConstants.OverviewDays`. */
const OverviewDays = 14;

/** A run as the demo stores it; the reply adds what the server computes. @internal */
type DemoRun = Omit<RunModel, 'isAttentionNeeded' | 'message'> & { readonly message?: DemoTextKey };

/** How long a started run waits, and then works (milliseconds). @internal */
const RunStepMs = 2000;

/** The runs that capture post details, as the service's `ContentSourceCollectionSelection.DetailsTypes`. */
const DemoDetailsKinds: ReadonlySet<RunModel['type']> = new Set(['capture', 'postFollowUpCapture']);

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
  return { media: urls.map((url) => ({ type: MediaType.Image, url })) };
}

/** An offline synthetic service; `failingReads` names reads that answer 503, by the last name in their path. */
export function createDemoScfdClient(texts: () => DemoTexts, failingReads: readonly string[] = []): ScfdClient {
  const say = createDemoSay(texts);
  const now = () => new Date().toISOString();
  let sequence = 40;
  const id = () => '00000000-0000-4000-8000-' + String(sequence++).padStart(12, '0');
  const fixed = (n: number) => '00000000-0000-4000-8000-' + String(n).padStart(12, '0');
  const tenantId = fixed(1);
  const ago = (minutes: number) => new Date(Date.now() - minutes * 60_000).toISOString();
  const tenants = [{ id: tenantId, slug: 'ocharo', name: 'Ocharo', status: 'active', createdAtUtc: ago(60 * 24 * 30) }];
  /** A publisher registered at `at` and not saved since. */
  const registeredAt = (at: string) => ({ createdAt: at, updatedAt: at });
  const publishers: DemoPublisher[] = DemoPublishers.map((publisher, index) => ({
    id: fixed(100 + index),
    key: demoKeyOf(publisher.name),
    ...publisher,
    ...registeredAt(ago(60 * 24 * 30)),
  }));
  /** The id of the publisher of this name, declared on first use. */
  const contentPublisherId = (name: string) => {
    const known = publishers.find((publisher) => publisher.name === name);
    if (known) return known.id;
    const row: DemoPublisher = {
      id: id(),
      key: freeDemoKey(
        demoKeyOf(name),
        publishers.map((publisher) => publisher.key),
      ),
      name,
      description: 'demo.publishers.other',
      ...registeredAt(now()),
    };
    publishers.push(row);
    return row.id;
  };

  /** The demo sources, one per entry of `sources`, in the same order: what each is and how it is read. */
  const demoContentSources: DemoContentSource[] = [...DemoContentSources];
  let contentSourceSequence = 200;
  /** Builds a registered source from its demo record; a catalog source is off while its entry is. */
  const contentSourceOf = (demo: DemoContentSource, isTurnedOn = true): ContentSourceModel => ({
    id: fixed(contentSourceSequence++),
    key: demoKeyOf(demo.name),
    platformInstanceType: demo.platformInstanceType,
    url: demo.url,
    readMethod: demo.readMethod,
    name: demo.name,
    contentPublisherId: contentPublisherId(demo.publisher),
    ...(DemoCatalogOf[demo.publisher] ? { catalogKey: DemoCatalogOf[demo.publisher]!.key } : {}),
    isTurnedOn,
    robotsPolicyType: 'obey',
    isAiAllowed: false,
    modelProcessingModeType: 'off',
    retentionClass: 'standard',
    capabilityPolicy: {},
    status: 'active',
    stateSinceUtc: ago(60 * 24 * 30),
    createdAtUtc: ago(60 * 24 * 30),
  });
  const sources: ContentSourceModel[] = DemoContentSources.map((demo) =>
    contentSourceOf(demo, demo.publisher !== 'Kultura'),
  );
  const demoOf = (contentSourceId: string) =>
    demoContentSources[sources.findIndex((source) => source.id === contentSourceId)];
  const isAvailable = (contentSourceId: string) => !demoOf(contentSourceId)?.isUnloaded;
  const sectionUrl = (demo: DemoContentSource, path: string) => new URL(path, demo.url).href;
  /** The section of a source an address names, as its capabilities list it. */
  const sectionAt = (contentSourceId: string, url?: string) => {
    const demo = demoOf(contentSourceId);
    return demo?.sections.find((section) => sectionUrl(demo, section.path) === url);
  };
  const health = new Map<string, DemoHealth>(
    sources.map((source) => [
      source.id,
      { hostKey: new URL(source.url).host, minDelayMs: 5000, consecutiveFailures: 0 },
    ]),
  );

  /** An entry as the instance keeps it, before the sources it set up are listed. */
  type DemoCatalogRow = Omit<CatalogContentSourceModel, 'contentSources' | 'description'> & {
    readonly description: DemoPublisherLine;
  };
  const catalogRows: DemoCatalogRow[] = [
    ...Object.entries(DemoCatalogOf).map(([publisher, { key, kind }]): DemoCatalogRow => {
      const members = DemoContentSources.filter((demo) => demo.publisher === publisher);
      const off = key === DemoOffKey;
      return {
        key,
        catalog: key.split('.')[0]!,
        name: publisher,
        description: DemoPublishers.find((row) => row.name === publisher)?.description ?? 'demo.publishers.other',
        type: kind,
        hosts: members.map((demo) => ({ platformInstanceType: demo.platformInstanceType, url: demo.url })),
        channels: members.reduce((total, demo) => total + Math.max(1, demo.sections.length), 0),
        status: off ? 'off' : 'on',
        updatedAtUtc: ago(off ? 60 * 24 * 3 : 60 * 24 * 30),
        updatedBy: off ? 'demo-operator' : 'existing',
      };
    }),
    ...DemoNewEntries.map((entry): DemoCatalogRow => ({
      ...entry,
      catalog: entry.key.split('.')[0]!,
      status: 'new',
      updatedAtUtc: null,
      updatedBy: null,
    })),
  ];
  /** An entry with the sources it set up on this instance. */
  const entryOf = (row: DemoCatalogRow): CatalogContentSourceModel => ({
    ...row,
    description: say(row.description),
    contentSources: sources
      .filter((source) => source.catalogKey === row.key)
      .map((source) => ({ contentSourceId: source.id, name: source.name })),
  });
  /** Turns an entry on or off; a `new` entry is set up first, one source per address. */
  function switchCatalogEntry(row: DemoCatalogRow, isTurnedOn: boolean) {
    if (isTurnedOn && row.status === CatalogStatus.New) {
      for (const host of row.hosts) {
        const demo: DemoContentSource = {
          name: host.url.replace(/^https?:\/\/(www\.)?/, '').replace(/\/$/, ''),
          platformInstanceType: host.platformInstanceType,
          url: host.url,
          readMethod: host.platformInstanceType === 'instagram' ? 'api' : 'page',
          publisher: row.name,
          sections: [],
        };
        demoContentSources.push(demo);
        const source = { ...contentSourceOf(demo), catalogKey: row.key };
        sources.push(source);
        health.set(source.id, { hostKey: new URL(source.url).host, minDelayMs: 5000, consecutiveFailures: 0 });
      }
    }
    for (const [index, source] of sources.entries())
      if (source.catalogKey === row.key) sources[index] = { ...source, isTurnedOn };
    const next: DemoCatalogRow = {
      ...row,
      status: (isTurnedOn ? 'on' : 'off') satisfies CatalogStatus,
      updatedAtUtc: now(),
      updatedBy: 'demo-operator',
    };
    catalogRows[catalogRows.indexOf(row)] = next;
    return next;
  }

  const afisha = sources[0]!;
  const schedule = (kind: ScheduleModel['type'], every: string): ScheduleModel => ({
    id: id(),
    type: kind,
    modeType: 'interval',
    every,
    isEnabled: true,
    timeZone: 'Asia/Tashkent',
  });
  const pipelines: PipelineModel[] = [
    { name: 'Afisha · Fashion', label: 'Fashion', path: '/ru/fashion', at: 5 },
    { name: 'Afisha · Exhibitions', label: 'Exhibitions', path: '/ru/exhibitions', at: 6 },
  ].map((row) => ({
    id: fixed(row.at),
    contentSourceId: afisha.id,
    name: row.name,
    status: 'active',
    isPinned: true,
    aiModeType: 'off',
    scopeKey: row.path,
    scope: { url: `https://www.afisha.uz${row.path}`, isRestrictedToPath: true, parameters: {} },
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
    counts: Partial<DemoRun>,
  ): DemoRun => ({
    id: id(),
    pipelineId: pipeline.id,
    type: 'capture',
    triggerType: 'schedule',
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
  const runs: DemoRun[] = [
    run(fashion, 48, 'partial', {
      captured: 4,
      discovered: 23,
      pages: 5,
      completionReasonType: RunReasonType.PageLimit,
      sections: [
        {
          url: fashion.scope.url!,
          categoryId: id(),
          status: RunSectionStatus.Stopped,
          stopReasonType: RunReasonType.PageLimit,
        },
      ],
    }),
    run(exhibitions, 48, 'completed', { captured: 4, discovered: 26, unchanged: 22, pages: 3 }),
    run(fashion, 49, 'completed', { type: 'refresh', captured: 1, unchanged: 3, pages: 1 }),
    run(exhibitions, 60 * 6 + 48, 'failed', {
      failed: 1,
      fetchOutcomeType: FetchOutcomeType.FetchTimeout,
      message: 'fetches.deadline_expired',
    }),
    run(fashion, 8 * 60 + 40, 'completed', { captured: 4, discovered: 4, pages: 1 }),
  ];

  /** The language a synthetic title is written in: Cyrillic is Russian, Latin English. */
  const languageOf = (title: string) => ({ code: CyrillicScript.test(title) ? 'ru' : 'en', isMixed: false });

  /** A synthetic post of the pipeline's source, first seen `minutesAgo`. */
  const post = (
    pipeline: PipelineModel,
    title: string,
    kind: PostType,
    minutesAgo: number,
    extra: Partial<PostModel['base']> = {},
    revision = 1,
  ): PostModel => {
    const postId = id();
    return {
      id: postId,
      status: 'live',
      revision,
      base: { schema: 'wod.post.v1', type: kind, title, language: languageOf(title), ...extra },
      links: [
        {
          id: id(),
          contentSourceId: pipeline.contentSourceId,
          externalKey: postId,
          url: `${pipeline.scope.url}/${postId.slice(-4)}`,
          roleType: 'primary',
          status: 'live',
          capturedAtUtc: ago(minutesAgo),
        },
      ],
      fieldSources: {},
      firstSeenAtUtc: ago(minutesAgo),
      lastUpdatedAtUtc: ago(minutesAgo),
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
          dates: [{ roleType: 'start', value: '2026-11-21T12:00:00Z', precisionLevel: 'minute' }],
          location: {
            mentions: [
              { text: 'Дворец творчества молодёжи', type: 'venue' },
              { text: 'Ташкент', type: 'city' },
              { text: 'просп. Мустакиллик, 2', type: 'address' },
            ],
          },
          prices: [{ raw: '150 000 сум', currency: 'UZS', roleType: 'ticket', free: false }],
          text: 'Показ осенних коллекций ташкентских дизайнеров.',
          postedAt: { value: '2026-10-14T09:00:00Z', precisionLevel: 'day' },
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
    ).map(([title, extra]) => ({ post: post(fashion, title, PostType.News, 48, extra), pipelineId: fashion.id })),
    {
      post: post(
        exhibitions,
        'Ceramics of Rishtan: a retrospective',
        PostType.Event,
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
    ].map((title) => ({ post: post(exhibitions, title, PostType.News, 48), pipelineId: exhibitions.id })),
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
          { roleType: 'start', value: startsAt, precisionLevel: 'day' },
          { roleType: 'end', value: endsAt, precisionLevel: 'day' },
        ],
        postedAt: { value: postedAt, precisionLevel: 'day' },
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
      status: 'gone',
      links: entry.post.links.map((link) => ({ ...link, status: 'gone' })),
      lastUpdatedAtUtc: ago(goneMinutesAgo),
    },
    goneAt: ago(goneMinutesAgo),
  });
  // News and listing posts, an Uzbek one, and a few gone posts, so every general filter and sort shows something.
  posts.push(
    {
      post: post(fashion, 'Tashkent Fashion Week dates announced', 'news', 30, {
        text: 'The spring week runs over five days at Humo Arena.',
        postedAt: { value: ago(60 * 26).slice(0, IsoDateLength), precisionLevel: 'day' },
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
        language: { code: 'uz', isMixed: false },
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
            { revision: 2, at: ago(49), updatedFields: ['location'] },
            { revision: 1, at: ago(8 * 60 + 40), updatedFields: ['created'] },
          ]
        : [{ revision: 1, at: row.firstSeenAtUtc, updatedFields: ['created'] }],
    ]),
  );

  const subscriptions: SubscriptionModel[] = [fashion, exhibitions].map((pipeline) => ({
    id: id(),
    tenantId,
    type: SubscriptionType.Channel,
    pipelineId: pipeline.id,
    rules: [],
    schema: 'wod.event.v1',
    modeType: 'pull',
    backfillModeType: 'none',
    status: 'active',
    context: {},
    createdAtUtc: ago(60 * 24 * 10),
  }));

  /** Three more sources run by stages, so every state the Overview reads shows somewhere. */
  const contentSourceByKey = (key: string) => sources.find((source) => source.key === key)!;
  const [anons, uzexpo, caex] = [
    contentSourceByKey('anons_uz'),
    contentSourceByKey('uzexpocentre_uz'),
    contentSourceByKey('caex_uz'),
  ];
  const StageDefaults = {
    postPreviewCapture: { batchSize: 5, walkType: 'new' as const },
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
    source: ContentSourceModel,
    at: number,
    label: string,
    path: string,
    schedules: ScheduleModel[],
  ): PipelineModel => ({
    id: fixed(at),
    contentSourceId: source.id,
    name: `${source.name} · ${label}`,
    status: 'active',
    isPinned: true,
    aiModeType: 'off',
    scopeKey: path,
    scope: { url: new URL(path, source.url).href, isRestrictedToPath: true, parameters: {} },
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
    type: 'postPreviewCapture' as const,
    failed: 1,
    fetchOutcomeType: FetchOutcomeType.RateLimited,
    completionReasonType: RunReasonType.SourceOutcome,
    message: 'demo.too_many_requests' as const,
  };
  /** The run the demo keeps in progress: it never ends, so the Overview always has a running stage to show. */
  const inProgress: DemoRun = {
    ...run(anonsExhibitions, 0, 'running', { type: 'postContentProcessing', captured: 6 }),
    finishedAtUtc: undefined,
  };
  runs.push(
    run(concerts, 35, 'failed', refused),
    run(concerts, 50, 'failed', refused),
    run(concerts, 65, 'failed', refused),
    run(concerts, 120, 'cancelled', {
      type: 'postContentProcessing',
      completionReasonType: RunReasonType.Cancelled,
      captured: 2,
    }),
    inProgress,
    run(anonsExhibitions, 7, 'completed', { type: 'postContentProcessing', captured: 5, unchanged: 1 }),
    run(anonsExhibitions, 60 * 24 * 3 + 60 * 6, 'completed', { type: 'postPreviewCapture', discovered: 18, pages: 2 }),
    run(halls, 25, 'failed', {
      type: 'postPreviewCapture',
      failed: 1,
      fetchOutcomeType: FetchOutcomeType.FetchTimeout,
      completionReasonType: RunReasonType.SourceOutcome,
      message: 'fetches.deadline_expired',
    }),
    run(halls, 145, 'completed', { type: 'postPreviewCapture', discovered: 9, pages: 1 }),
    run(halls, 60 * 5, 'completed', { type: 'postContentProcessing', captured: 4 }),
    run(calendar, 20, 'completed', { type: 'postPreviewCapture', discovered: 14, pages: 2 }),
    run(calendar, 60, 'completed', { type: 'postContentProcessing', captured: 3, unchanged: 11 }),
    run(calendar, 80, 'completed', { type: 'postPreviewCapture', discovered: 3, pages: 1 }),
  );
  // A long run with a few failures among its successes; its own id keeps the demo's sequence where it was.
  runs.push({
    ...inProgress,
    id: '00000000-0000-4000-8002-000000000001',
    status: 'partial',
    queuedAtUtc: ago(60 * 24 + 13),
    startedAtUtc: ago(60 * 24 + 12),
    finishedAtUtc: ago(60 * 24),
    captured: 97,
    unchanged: 13,
    failed: 8,
    completionReasonType: RunReasonType.ItemLimit,
    fetchOutcomeType: FetchOutcomeType.UnexpectedContent,
    message: 'steps.unreadable',
  });
  /** New posts per UTC day the demo keeps no post for, by source: each `history` and caex.uz's earlier weeks. */
  const pastNewPosts = new Map<string, Map<string, number>>();
  const utcDayAgo = (days: number) =>
    new Date(Date.now() - days * MillisecondsPerDay).toISOString().slice(0, IsoDateLength);
  const addPastNewPosts = (contentSourceId: string, day: string, count: number) => {
    if (count <= 0) return;
    const days = pastNewPosts.get(contentSourceId) ?? new Map<string, number>();
    days.set(day, (days.get(day) ?? 0) + count);
    pastNewPosts.set(contentSourceId, days);
  };
  sources.forEach((source, index) =>
    demoContentSources[index]?.history?.forEach((count, at, history) =>
      addPastNewPosts(source.id, utcDayAgo(history.length - at), count),
    ),
  );
  /** caex.uz's Calendar over 22 earlier weeks, from 9 days back; its ids sit apart from the demo's sequence. */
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
    const kinds: RunModel['type'][] = [
      ...Array.from({ length: 1 + (daysAgo % 3) }, () => 'postPreviewCapture' as const),
      ...Array.from({ length: daysAgo % 4 === 0 ? 0 : 1 + (daysAgo % 2) }, () => 'postContentProcessing' as const),
    ];
    kinds.forEach((kind, at) => {
      const finished = new Date(`${day}T${String(9 + at).padStart(2, '0')}:30:00Z`).getTime();
      const failed = kind === WorkType.PostPreviewCapture && at === 0 && (daysAgo === 23 || daysAgo === 61);
      runs.push({
        id: `00000000-0000-4000-8001-${String((pastSequence += 1)).padStart(12, '0')}`,
        pipelineId: calendar.id,
        type: kind,
        triggerType: 'schedule',
        status: failed ? 'failed' : 'completed',
        queuedAtUtc: new Date(finished - 120_000).toISOString(),
        startedAtUtc: new Date(finished - 60_000).toISOString(),
        finishedAtUtc: new Date(finished).toISOString(),
        captured: kind === WorkType.PostContentProcessing ? newPosts : 0,
        unchanged: kind === WorkType.PostContentProcessing ? 6 : 0,
        discovered: kind === WorkType.PostPreviewCapture ? newPosts + 8 : 0,
        failed: failed ? 1 : 0,
        pages: 1,
        requests: 1,
        bytes: 2048,
        ...(failed
          ? {
              fetchOutcomeType: FetchOutcomeType.FetchTimeout,
              completionReasonType: RunReasonType.SourceOutcome,
              message: 'fetches.deadline_expired',
            }
          : {}),
      });
    });
  }
  /* The unloaded source keeps what it collected three weeks ago; added last, so earlier demo ids do not move. */
  const fairs = stagePipeline(contentSourceByKey('craft_fair_site'), 11, 'Fairs', '/fairs', [
    stageSchedule('postPreviewCapture', 'PT6H'),
    stageSchedule('postFollowUpCapture', 'PT1H'),
  ]);
  pipelines.push(fairs);
  const fairsAge = 60 * 24 * 20;
  runs.push(
    run(fairs, fairsAge, 'completed', { type: 'postFollowUpCapture', captured: 2 }),
    run(fairs, fairsAge + 60, 'completed', { type: 'postPreviewCapture', discovered: 2 }),
  );
  for (const title of ['Spring craft fair opens in the old town', 'Pottery stalls return to the weekend market']) {
    const row = post(fairs, title, PostType.News, fairsAge);
    posts.push({ post: row, pipelineId: fairs.id });
    revisions.set(row.id, [{ revision: 1, at: row.firstSeenAtUtc, updatedFields: ['created'] }]);
  }
  /* A section collected by the calendar, whose last run a restart cut off, and a listing a capture processor read. */
  const rentals: PipelineModel = {
    ...stagePipeline(contentSourceByKey('olx_uz'), 12, 'Rentals', '/rentals', [
      { id: id(), type: 'capture', modeType: 'cron', cron: '0 6 * * *', isEnabled: true, timeZone: 'Asia/Tashkent' },
      {
        ...stageSchedule('postContentProcessing', 'PT1H'),
        stage: { batchSize: 20, processor: 'rental-terms@2', model: 'anthropic/claude-haiku-5-5', promptVersion: 3 },
      },
    ]),
  };
  pipelines.push(rentals);
  const rentalRead = run(rentals, 60 * 26, 'completed', { captured: 1, discovered: 1 });
  const rentalTerms = run(rentals, 60 * 25, 'completed', { type: 'postContentProcessing', captured: 1 });
  runs.push(run(rentals, 60 * 2, 'interrupted', { discovered: 12, pages: 1 }), rentalTerms, rentalRead);
  const flat = post(rentals, DemoPostTitle.RentalFlat, PostType.Listing, 60 * 26, {
    text: 'Две комнаты, 58 м², 4 этаж из 9. 400 $ в месяц. Предоплата за 3 месяца. Без залога.',
  });
  posts.push({ post: flat, pipelineId: rentals.id });
  revisions.set(flat.id, [{ revision: 1, at: flat.firstSeenAtUtc, updatedFields: ['created'] }]);
  /** What the capture processors made of a post, by post id. */
  const processing = new Map<string, PostProcessingModel[]>([
    [
      flat.id,
      [
        {
          captureId: id(),
          contentSourceId: rentals.contentSourceId,
          linkId: flat.links[0]!.id,
          runId: rentalTerms.id,
          processor: 'rental-terms@2:anthropic/claude-haiku-5-5:prompt-3',
          isCurrent: true,
          processedAtUtc: rentalTerms.finishedAtUtc!,
          runStatus: 'completed',
          output: {
            schema: 'rental-terms@2',
            fields: [
              {
                key: 'deposit',
                label: 'Deposit',
                status: 'absent',
                claims: [{ evidence: 'Без залога.', value: null }],
              },
              {
                key: 'advanceRent',
                label: 'Advance rent',
                status: 'present',
                claims: [{ evidence: 'Предоплата за 3 месяца.', value: { duration: { count: 3, unit: 'month' } } }],
              },
            ],
          },
        },
      ],
    ],
  ]);
  subscriptions.push({
    id: id(),
    tenantId,
    type: SubscriptionType.Tag,
    rules: ['music', 'theatre'],
    schema: 'wod.event.v1',
    modeType: 'pull',
    backfillModeType: 'none',
    status: 'active',
    context: {},
    createdAtUtc: ago(60 * 24 * 4),
  });
  /** Each subscription's own log; one added later follows nothing that was found before it. */
  const deliveryLogs = new Map(
    subscriptions.map((subscription) => [subscription.id, demoDeliveryLog(subscription, posts, id)]),
  );
  /** One subscriber keeps up, one stopped reading after its first event, and any other never read. */
  const readers = new Map<string, DemoReader>([
    [subscriptions[0]!.id, { at: ago(2), position: deliveryLogs.get(subscriptions[0]!.id)!.length }],
    [subscriptions[1]!.id, { at: ago(60 * 24 * 3), position: 1 }],
  ]);
  health.set(anons.id, {
    ...health.get(anons.id)!,
    pausedUntil: ago(-100),
    pauseReasonType: FetchOutcomeType.RateLimited,
    consecutiveFailures: 3,
    lastRefusal: {
      at: ago(35),
      outcomeType: FetchOutcomeType.RateLimited,
      message: 'demo.too_many_requests',
    },
  });
  health.set(uzexpo.id, { ...health.get(uzexpo.id)!, consecutiveFailures: 1 });
  /** A source's host health as the service answers it: a pause that ended is none. */
  const healthOf = (contentSourceId: string): ContentSourceHealthModel => {
    const stored = health.get(contentSourceId)!;
    const refusal = stored.lastRefusal;
    const host = { ...stored, lastRefusal: refusal && { ...refusal, message: say(refusal.message) } };
    if (!host.pausedUntil || new Date(host.pausedUntil) > new Date()) return host;
    const { hostKey, minDelayMs, consecutiveFailures, lastRefusal } = host;
    return { hostKey, minDelayMs, consecutiveFailures, ...(lastRefusal ? { lastRefusal } : {}) };
  };
  /** The posts each section's previews found, the newest first; the other sections found none. */
  const discoveries = new Map([
    [concerts.id, demoDiscoveries(concerts.scope.url!, (position) => fixed(5000 - position), ago)],
  ]);
  /** The Post FollowUp Capture stage's `pending` and `failed` for a section: its links still without details. */
  const backlogOf = (pipelineId: string) => {
    const found = discoveries.get(pipelineId) ?? [];
    return {
      pending: found.filter((row) => row.status === DiscoveryStatus.Pending).length,
      failed: found.filter((row) => row.status === DiscoveryStatus.Failed).length,
    };
  };

  /** Mirrors `RunAttention.IsMatch`: failed, interrupted, or partial for a reason other than its page or item limit. */
  const needsAttention = (row: DemoRun) =>
    row.status === RunStatus.Failed ||
    row.status === RunStatus.Interrupted ||
    (row.status === RunStatus.Partial &&
      row.completionReasonType !== RunReasonType.PageLimit &&
      row.completionReasonType !== RunReasonType.ItemLimit);
  /** A run as the API sends it, with the attention the server computes. */
  const served = (row: DemoRun): RunModel => ({
    ...row,
    message: row.message && say(row.message),
    isAttentionNeeded: needsAttention(row),
  });
  const runFeed = createDemoRunFeed();
  /** Tells the feed of a run's write, as the service does. */
  const announceRun = (row: DemoRun) => {
    const contentSourceId = pipelines.find((pipeline) => pipeline.id === row.pipelineId)!.contentSourceId;
    runFeed.announce({ runId: row.id, pipelineId: row.pipelineId, contentSourceId, status: row.status });
  };
  const updateRun = (row: DemoRun, change: Partial<DemoRun>) => {
    Object.assign(row, change);
    announceRun(row);
  };
  /** The steps a run's stage plans; a run of another kind has none. */
  const operationKeysOf = (row: Pick<DemoRun, 'pipelineId' | 'type'>) => {
    const stage = StageKinds.find((kind) => kind === row.type);
    const pipeline = pipelines.find((item) => item.id === row.pipelineId);
    const options = pipeline?.schedules.find((item) => item.type === stage)?.stage;
    return stage ? demoOperationKeys(stage, !!options?.model) : [];
  };
  /** Runs a queued run on its own: it waits, tells the feed of each step at work and completes, unless cancelled. */
  const execute = (row: DemoRun) => {
    const after = (status: RunModel['status'], ms: number, next: () => Partial<DemoRun>) =>
      setTimeout(() => {
        if (row.status === status) updateRun(row, next());
      }, ms);
    after(RunStatus.Queued, RunStepMs, () => {
      const progress = setInterval(() => {
        if (row.status === RunStatus.Running) announceRun(row);
        else clearInterval(progress);
      }, DemoStepMs);
      after(RunStatus.Running, demoRunMs(operationKeysOf(row)) || RunStepMs, () => ({
        status: RunStatus.Completed,
        finishedAtUtc: now(),
        discovered: 12,
        unchanged: 12,
        pages: 2,
      }));
      return { status: RunStatus.Running, startedAtUtc: now() };
    });
  };
  /** Pages a source's synthetic runs as `GET api/content-sources/{id}/runs` does. */
  const contentSourceRuns = (contentSourceId: string, params: URLSearchParams): Response => {
    if (!sources.some((source) => source.id === contentSourceId)) return missingSource(contentSourceId);
    const token = params.get('pageToken');
    const [queuedBefore = '', afterId = ''] = (token && readPageToken(token, 2)) || [];
    if (token && Number.isNaN(Date.parse(queuedBefore))) return demoProblem(say, 400, 'PageTokenInvalid');
    const asked = params.has('pageSize') ? Number(params.get('pageSize')) : ContentSourceRunLimits.default;
    const size = Number.isFinite(asked)
      ? Math.min(ContentSourceRunLimits.max, Math.max(1, Math.trunc(asked)))
      : ContentSourceRunLimits.default;
    const own = pipelines
      .filter((pipeline) => pipeline.contentSourceId === contentSourceId)
      .map((pipeline) => pipeline.id)
      .sort();
    const history = runs
      .filter((row) => own.includes(row.pipelineId))
      .map(served)
      .sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || (b.id < a.id ? -1 : b.id > a.id ? 1 : 0));
    const counted = own.map((pipelineId) => {
      const rows = history.filter((row) => row.pipelineId === pipelineId);
      return { pipelineId, all: rows.length, needsAttention: rows.filter((row) => row.isAttentionNeeded).length };
    });
    const pipelineId = params.get('pipelineId');
    const attention = params.get('isAttentionNeeded');
    const from = params.has('from') ? Date.parse(params.get('from')!) : undefined;
    const to = params.has('to') ? Date.parse(params.get('to')!) : undefined;
    if (Number.isNaN(from) || Number.isNaN(to) || (from !== undefined && to !== undefined && from >= to))
      return demoProblem(say, 400, 'runs.range_invalid');
    /** A range keeps the runs that finished inside `[from, to)`, so it drops the active ones. */
    const inRange = (row: Pick<RunModel, 'finishedAtUtc'>) => {
      if (from === undefined && to === undefined) return true;
      const finished = row.finishedAtUtc ? Date.parse(row.finishedAtUtc) : Number.NaN;
      return !Number.isNaN(finished) && (from === undefined || finished >= from) && (to === undefined || finished < to);
    };
    const matching = history.filter(
      (row) =>
        (!pipelineId || row.pipelineId === pipelineId) &&
        (attention === null || row.isAttentionNeeded === (attention === 'true')) &&
        inRange(row),
    );
    const rest = token
      ? matching.filter(
          (row) => row.queuedAtUtc < queuedBefore || (row.queuedAtUtc === queuedBefore && row.id < afterId),
        )
      : matching;
    const items = rest.slice(0, size);
    const last = items[items.length - 1];
    return reply({
      items,
      pageSize: size,
      ...(rest.length > size && last ? { nextPageToken: pageTokenOf([last.queuedAtUtc, last.id]) } : {}),
      totalCount: matching.length,
      counts: {
        all: history.length,
        needsAttention: history.filter((row) => row.isAttentionNeeded).length,
        pipelines: counted,
      },
    });
  };

  const enabled = (pipeline: PipelineModel, kind: ScheduleModel['type']) =>
    pipeline.schedules.find((row) => row.type === kind && row.isEnabled && row.modeType !== ScheduleModeType.Manual);
  const runAt = (row: DemoRun) => row.finishedAtUtc ?? row.queuedAtUtc;
  const postFollowUpCaptureOf = (row: DemoRun) => ({
    runId: row.id,
    pipelineId: row.pipelineId,
    type: row.type,
    triggerType: row.triggerType,
    at: runAt(row),
    status: row.status as 'completed',
    ...(row.completionReasonType ? { reasonType: row.completionReasonType } : {}),
    newPosts: row.captured,
    found: row.discovered,
  });

  /** Builds a source's overview from the demo's own records, as the service does from its tables. */
  const overviewOf = (source: ContentSourceModel): ContentSourceOverviewModel => {
    const own = pipelines.filter((pipeline) => pipeline.contentSourceId === source.id);
    const ownRuns = runs.filter((row) => own.some((pipeline) => pipeline.id === row.pipelineId));
    const sectionRows: ContentSourceSectionModel[] = own.map((pipeline) => {
      const capture = enabled(pipeline, 'capture');
      const checkEvery = enabled(pipeline, 'check')?.every;
      const readable =
        isAvailable(source.id) &&
        source.status === ContentSourceStatus.Active &&
        pipeline.status === PipelineStatus.Active;
      const collecting = readable && !!capture;
      const postFollowUpCaptureKind = readable
        ? (pipeline.schedules.find((row) => row.type === WorkType.Capture && row.isEnabled)?.type ??
          (['postFollowUpCapture', 'postPreviewCapture', 'postContentProcessing'] as const).find((kind) =>
            pipeline.schedules.some((row) => row.type === kind && !row.stage?.isDisabled),
          ))
        : undefined;
      const last = ownRuns.find((row) => row.pipelineId === pipeline.id);
      const lastCapture = ownRuns.find((row) => row.pipelineId === pipeline.id && row.type === WorkType.Capture);
      const maxPages = Number(pipeline.limits['maxPages']);
      const nextDueAt = collecting ? nextDueOf(capture, lastCapture) : undefined;
      const section = isAvailable(source.id) ? sectionAt(source.id, pipeline.scope.url) : undefined;
      return {
        pipelineId: pipeline.id,
        name: pipeline.name ?? source.name,
        ...(section ? { label: say(section.label) } : {}),
        ...(pipeline.scope.url ? { url: pipeline.scope.url } : {}),
        isCollecting: collecting,
        ...(postFollowUpCaptureKind ? { postFollowUpCaptureType: postFollowUpCaptureKind } : {}),
        isPaused: pipeline.status === PipelineStatus.Paused,
        ...(capture?.every ? { captureEvery: capture.every } : {}),
        ...(checkEvery ? { checkEvery } : {}),
        ...(Number.isFinite(maxPages) && maxPages > 0 ? { maxPages } : {}),
        ...(last ? { lastRun: postFollowUpCaptureOf(last) } : {}),
        ...(nextDueAt ? { nextDueAt } : {}),
        posts: posts.filter((row) => row.pipelineId === pipeline.id).length,
        subscribers: subscriptions.filter(
          (row) => row.pipelineId === pipeline.id && row.status === SubscriptionStatus.Active,
        ).length,
      };
    });
    const details = ownRuns.filter((row) => DemoDetailsKinds.has(row.type));
    const lastPostFollowUpCapture = details[0];
    const lastSuccessfulPostFollowUpCapture = details.find(
      (row) => row.status === RunStatus.Completed || row.status === RunStatus.Partial,
    );
    const nextPostFollowUpCaptureAt = sectionRows
      .map((row) => row.nextDueAt)
      .filter((value): value is string => !!value)
      .sort()[0];
    const host = healthOf(source.id);
    const state = host.pausedUntil
      ? 'needsAttention'
      : ownRuns.some((row) => row.status === RunStatus.Queued || row.status === RunStatus.Running)
        ? 'collecting'
        : host.consecutiveFailures >= 3 || lastPostFollowUpCapture?.status === RunStatus.Failed
          ? 'needsAttention'
          : sectionRows.some((row) => row.isCollecting)
            ? 'healthy'
            : 'idle';
    /** The source's new posts on one UTC day: those the demo keeps, and the ones it only counts. */
    const newPostsOn = (day: string) =>
      (pastNewPosts.get(source.id)?.get(day) ?? 0) +
      posts.filter(
        (row) => own.some((pipeline) => pipeline.id === row.pipelineId) && row.post.firstSeenAtUtc.startsWith(day),
      ).length;
    return {
      contentSourceId: source.id,
      key: source.key,
      name: source.name,
      platformInstanceType: source.platformInstanceType,
      url: source.url,
      readMethod: source.readMethod,
      contentPublisherId: source.contentPublisherId,
      ...(source.catalogKey ? { catalogKey: source.catalogKey } : {}),
      status: state,
      contentSourceStatus: source.status,
      isAvailable: isAvailable(source.id),
      ...(lastPostFollowUpCapture ? { lastPostFollowUpCapture: postFollowUpCaptureOf(lastPostFollowUpCapture) } : {}),
      ...(lastSuccessfulPostFollowUpCapture
        ? { lastSuccessfulPostFollowUpCapture: postFollowUpCaptureOf(lastSuccessfulPostFollowUpCapture) }
        : {}),
      ...(nextPostFollowUpCaptureAt ? { nextPostFollowUpCaptureAt } : {}),
      processedCount: demoProcessedCount(say, contentSourcePosts(source.id)),
      newPostsDaily: Array.from({ length: OverviewDays }, (_, at) => newPostsOn(utcDayAgo(OverviewDays - 1 - at))),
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
    row.isEnabled && row.modeType !== ScheduleModeType.Manual && row.stage?.isDisabled !== true;
  /** The next time a calendar schedule comes due; the demo reads its minute and hour, and runs it every day. */
  const nextSlotOf = (cron: string) => {
    const [minute, hour] = cron.split(' ').map(Number);
    const slot = new Date();
    slot.setUTCHours((hour || 0) - TashkentUtcOffsetHours, minute || 0, 0, 0);
    while (slot.getTime() <= Date.now()) slot.setUTCDate(slot.getUTCDate() + 1);
    return slot.toISOString();
  };
  /** When a schedule comes due: its stored time, its calendar's next, else its newest run plus whole intervals. */
  const nextDueOf = (row: ScheduleModel, newest?: DemoRun) => {
    if (row.nextDueAtUtc) return row.nextDueAtUtc;
    if (row.cron) return nextSlotOf(row.cron);
    const every = secondsOf(row.every) * 1000;
    if (!every) return undefined;
    const base = newest ? new Date(runAt(newest)).getTime() : demoStarted;
    return new Date(base + Math.max(1, Math.ceil((Date.now() - base) / every)) * every).toISOString();
  };
  const SeverityOrder = { danger: 0, warning: 1 } as const;
  /** The failed run's fetch outcome as an attention row's reason, when the run had one. */
  const outcomeReason = (runId: string) => {
    const reason = runs.find((row) => row.id === runId)?.fetchOutcomeType;
    return reason ? { reasonType: reason } : {};
  };

  /** Builds `GET api/content-sources/{id}/summary` from the demo's own runs, schedules, backlog and host health. */
  const summaryOf = (source: ContentSourceModel): ContentSourceSummaryModel => {
    const own = pipelines.filter((pipeline) => pipeline.contentSourceId === source.id);
    const ownRuns = runs
      .filter((row) => own.some((pipeline) => pipeline.id === row.pipelineId))
      .sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || (b.id < a.id ? -1 : b.id > a.id ? 1 : 0));
    const sections: ContentSourceSummarySectionModel[] = own
      .filter(
        (pipeline) =>
          isAvailable(source.id) &&
          source.status === ContentSourceStatus.Active &&
          pipeline.status === PipelineStatus.Active,
      )
      .map((pipeline) => ({
        pipelineId: pipeline.id,
        name: pipeline.name ?? source.name,
        ...(pipeline.scope.url ? { url: pipeline.scope.url } : {}),
        subscribers: subscriptions.filter(
          (row) => row.pipelineId === pipeline.id && row.status === SubscriptionStatus.Active,
        ).length,
        stages: StageKinds.map((kind): ContentSourceStageSummaryModel => {
          const stageRuns = ownRuns.filter((row) => row.pipelineId === pipeline.id && row.type === kind);
          const last = stageRuns.find((row) => FinishedStatuses.includes(row.status));
          const active = stageRuns.find((row) => ActiveStatuses.includes(row.status));
          const driver = pipeline.schedules.find((row) => row.type === kind && isAutomatic(row));
          const nextDueAt = driver ? nextDueOf(driver, stageRuns[0]) : undefined;
          const every = secondsOf(driver?.every) * 1000;
          return {
            type: kind,
            modeType: driver ? 'scheduled' : 'onDemand',
            ...(driver?.every ? { every: driver.every } : {}),
            ...(last ? { lastRun: postFollowUpCaptureOf(last) } : {}),
            ...(active ? { activeRun: postFollowUpCaptureOf(active) } : {}),
            ...(nextDueAt ? { nextDueAt } : {}),
            isOverdue: !!nextDueAt && every > 0 && Date.now() - new Date(nextDueAt).getTime() > every,
            ...(kind === WorkType.PostFollowUpCapture ? backlogOf(pipeline.id) : {}),
          };
        }),
      }));

    const attention: ContentSourceAttentionModel[] = [];
    for (const section of sections)
      for (const stage of section.stages) {
        const where = { pipelineId: section.pipelineId, stageType: stage.type };
        const last = stage.lastRun;
        const ended = last?.status as RunModel['status'] | undefined;
        // A cancelled or interrupted run resolves itself, and the header shows a late schedule: neither is attention.
        if (last && ended === RunStatus.Failed)
          attention.push({
            type: 'stageFailed',
            severityLevel: 'danger',
            ...where,
            at: last.at,
            ...outcomeReason(last.runId),
          });
        // The backlog item counts the queued and the failed items together, as the service does.
        const waiting = (stage.pending ?? 0) + (stage.failed ?? 0);
        if (
          stage.type === WorkType.PostFollowUpCapture &&
          waiting > 0 &&
          ended !== RunStatus.Completed &&
          ended !== RunStatus.Partial
        )
          attention.push({ type: 'backlog', severityLevel: 'warning', ...where, count: waiting });
      }
    const host = healthOf(source.id);
    const failedRuns = ownRuns.filter((row) => row.status === RunStatus.Failed);
    if (host.consecutiveFailures > 0)
      attention.push({
        type: 'consecutiveFailures',
        severityLevel: host.consecutiveFailures >= 3 ? 'danger' : 'warning',
        count: host.consecutiveFailures,
        ...(failedRuns[0] ? { at: runAt(failedRuns[0]) } : {}),
      });
    if (host.pausedUntil)
      attention.push({
        type: 'hostPaused',
        severityLevel: 'warning',
        ...(host.pauseReasonType ? { reasonType: host.pauseReasonType } : {}),
      });
    const success = ownRuns.find(
      (row) =>
        DemoDetailsKinds.has(row.type) && (row.status === RunStatus.Completed || row.status === RunStatus.Partial),
    );
    if (host.lastRefusal && (!success || host.lastRefusal.at > runAt(success)))
      attention.push({
        type: 'refusal',
        severityLevel: 'danger',
        at: host.lastRefusal.at,
        reasonType: host.lastRefusal.outcomeType,
      });
    const week = Date.now() - DaysPerWeek * MillisecondsPerDay;
    const flagged = ownRuns.filter((row) => needsAttention(row) && new Date(runAt(row)).getTime() >= week);
    if (flagged.length)
      attention.push({
        type: 'runsNeedAttention',
        severityLevel: 'warning',
        count: flagged.length,
        at: runAt(flagged[0]!),
      });
    const ordered = attention
      .map((row, index) => ({ row, index }))
      .sort(
        (a, b) =>
          SeverityOrder[a.row.severityLevel] - SeverityOrder[b.row.severityLevel] ||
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
      const kind = StageKinds.find((stage) => stage === row.type);
      if (!kind || !row.finishedAtUtc || new Date(row.finishedAtUtc).getTime() < since) continue;
      const entry = dayOf(row.finishedAtUtc);
      entry.runs[kind] = (entry.runs[kind] ?? 0) + 1;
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
      contentSourceId: source.id,
      sections,
      attention: ordered,
      days: [...days.entries()].sort(([a], [b]) => a.localeCompare(b)).map(([day, entry]) => ({ day, ...entry })),
    };
  };

  const contentSourcePosts = (itemId: string) =>
    posts
      .filter((row) =>
        pipelines.some((pipeline) => pipeline.id === row.pipelineId && pipeline.contentSourceId === itemId),
      )
      .map(({ post: row, pipelineId, startsAt, endsAt, goneAt }) => ({
        postId: row.id,
        title: row.base.title,
        type: row.base.type ?? PostType.Other,
        status: row.status,
        revision: row.revision,
        firstSeenAt: row.firstSeenAtUtc,
        lastUpdatedAt: row.lastUpdatedAtUtc,
        pipelineId,
        ...(startsAt ? { startsAt } : {}),
        ...(endsAt ? { endsAt } : {}),
        ...(row.base.postedAt ? { postedAt: row.base.postedAt.value } : {}),
        ...(row.base.language ? { language: row.base.language.code } : {}),
        venue: row.base.location?.mentions.find((mention) => mention.type === LocationType.Venue)?.text,
        city: row.base.location?.mentions.find((mention) => mention.type === LocationType.City)?.text,
        url: row.links[0]?.url,
        imageUrl: row.base.media?.find((item) => item.type === MediaType.Image)?.url,
        imageUrls: row.base.media?.filter((item) => item.type === MediaType.Image).map((item) => item.url) ?? [],
        text: row.base.text,
        ...(goneAt ? { goneAt } : {}),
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
  const filterRowOf = (post: ReturnType<typeof contentSourcePosts>[number]): FilterRow => ({
    postId: post.postId,
    title: post.title ?? '',
    text: post.text ?? '',
    type: post.type,
    section: post.pipelineId,
    language: post.language,
    availability: post.status === PostStatus.Gone ? 'gone' : 'live',
    postedAt: post.postedAt,
    firstSeenAt: post.firstSeenAt,
    goneAt: post.goneAt,
  });
  /** A section as the service names it: by its declared label, else by the pipeline that collects it. */
  const sectionLabelOf = ({ contentSourceId, scope, name }: PipelineModel) => {
    const section = sectionAt(contentSourceId, scope.url);
    if (section) return say(section.label);
    return scope.url ? (name ?? say('label.facets.section')) : say('label.sections.whole_source');
  };
  const languageLabel = (code: string) =>
    code === 'en' || code === 'ru' || code === 'uz' ? say(`label.languages.${code}`) : code.toUpperCase();

  /** The contract's general query over synthetic rows: search, key filters, the three sorts and facets. */
  function filterQuery<Item>(
    contentSourceId: string,
    entries: readonly { row: FilterRow; item: Item }[],
    query: ContentSourcePostQuery,
  ) {
    const search = query.search?.trim().toLowerCase().slice(0, SearchMaxLength) ?? '';
    const known = ['type', 'section', 'language', 'availability'] as const;
    const chosen = Object.entries(query.filters ?? {}).filter(
      (entry): entry is [string, readonly string[]] => Array.isArray(entry[1]) && entry[1].length > 0,
    );
    const ignored = chosen.map(([key]) => key).filter((key) => !(known as readonly string[]).includes(key));
    const active = chosen.filter(([key]) => (known as readonly string[]).includes(key));
    const valueOf = (row: FilterRow, key: string) =>
      key === ContentSourcePostFilterKey.Type
        ? row.type
        : key === ContentSourcePostFilterKey.Section
          ? row.section
          : key === ContentSourcePostFilterKey.Language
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
    const sort = query.sortType ?? 'posted';
    hits.sort(({ row: a }, { row: b }) => {
      if (sort === ContentSourcePostSortType.Collected) return time(b.firstSeenAt) - time(a.firstSeenAt);
      if (sort === ContentSourcePostSortType.Deleted) {
        const goneA = a.availability === PostStatus.Gone ? time(a.goneAt) || 0 : -Infinity;
        const goneB = b.availability === PostStatus.Gone ? time(b.goneAt) || 0 : -Infinity;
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
      type: DemoPostTypes.map((value) => ({ value, label: say(`label.types.${value}`) })),
      section: pipelines
        .filter((pipeline) => pipeline.contentSourceId === contentSourceId)
        .map((pipeline) => ({ value: pipeline.id, label: sectionLabelOf(pipeline) })),
      language: [...new Set(rows.flatMap((row) => (row.language ? [row.language] : [])))]
        .sort()
        .map((value) => ({ value, label: languageLabel(value) })),
      availability: [
        { value: 'live', label: say('label.availability.live') },
        { value: 'gone', label: say('label.availability.gone') },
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
        label: say(`label.facets.${key}`),
        options: withSelected(key, optionsOf[key]).map((option) => ({
          ...option,
          count: searched.filter(({ row }) => valueOf(row, key) === option.value && passes(row, key)).length,
        })),
      })),
    };
  }

  function queryPosts(contentSourceId: string, query: ContentSourcePostQuery) {
    return filterQuery(
      contentSourceId,
      contentSourcePosts(contentSourceId).map((post) => {
        const item: Partial<typeof post> = { ...post };
        delete item.text;
        return { row: filterRowOf(post), item: item as ContentSourcePostModel };
      }),
      query,
    );
  }

  /** The processed posts under the same general query; each reads its filter facts from its saved post. */
  function queryProcessed(contentSourceId: string, query: ContentSourcePostQuery) {
    const saved = contentSourcePosts(contentSourceId);
    const rowsById = new Map(saved.map((post) => [post.postId, filterRowOf(post)]));
    const processed = demoProcessedPage(say, saved, new URLSearchParams({ limit: String(saved.length + 1) })).items;
    return filterQuery(
      contentSourceId,
      processed.flatMap((item) => {
        const row = rowsById.get(item.postId);
        return row ? [{ row, item }] : [];
      }),
      query,
    );
  }

  /** The AI's synthetic reading of Afisha.uz and the subjects it found, built on first use. */
  let subjects: ReturnType<typeof demoSubjects> | undefined;
  const subjectsOf = () => (subjects ??= demoSubjects(say, afisha.id, contentSourcePosts(afisha.id), fixed));

  /** Every media size the policy can hold, in the order Media lists them. */
  const imagePresets: readonly ContentSourceImagePreset[] = ['s1', 's2', 's3', 's4', 's5'];
  /** The demo's media policy, held in memory as the real API holds it in settings: Media reads and saves it. */
  let imagePolicy: ContentSourceImagePolicyModel = { postPresets: ['s1', 's3', 's5'], hasFilesConfigured: true };

  const reply = (data: unknown) => Response.json({ data });
  const missing = () => demoProblem(say, 404, 'demo.not_found');
  const missingSource = (contentSourceId: string) =>
    demoProblem(say, 404, 'content_sources.not_found', { contentSourceId });
  const missingPipeline = (pipelineId: string) => demoProblem(say, 404, 'pipelines.not_found', { pipelineId });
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
      const read = path.filter((part) => !DemoIdPattern.test(part)).at(-1)!;
      if (failingReads.includes(read)) return demoProblem(say, 503, 'demo.read_fails', { read });
      if (resource === DemoResource.Tenants) return reply(tenants);
      if (resource === DemoResource.Settings && itemId === DemoItem.ContentSourceImages) return reply(imagePolicy);
      if (resource === DemoResource.ContentSources && itemId === DemoItem.Catalog)
        return reply(catalogRows.map(entryOf));
      if (resource === DemoResource.ContentSources && itemId === DemoItem.Overview)
        return reply(sources.filter((source) => source.isTurnedOn).map(overviewOf));
      if (resource === DemoResource.ContentPublishers && !itemId)
        return reply(publishers.map((row) => ({ ...row, description: say(row.description) })));
      if (resource === DemoResource.ContentSources && itemId && path[3] === DemoSegment.Posts)
        return reply(
          contentSourcePosts(itemId).slice(0, Number(url.searchParams.get('limit') ?? DefaultContentSourcePostsLimit)),
        );
      if (resource === DemoResource.ContentSources && itemId && path[3] === DemoSegment.Processed && path[4]) {
        const details = demoProcessedPost(say, contentSourcePosts(itemId), path[4]);
        return details ? reply(details) : missing();
      }
      if (resource === DemoResource.ContentSources && itemId && path[3] === DemoSegment.Runs)
        return contentSourceRuns(itemId, url.searchParams);
      if (resource === DemoResource.ContentSources && itemId && path[3] === DemoSegment.Summary) {
        const source = sources.find((row) => row.id === itemId);
        return source ? reply(summaryOf(source)) : missingSource(itemId);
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
      if (resource === DemoResource.ContentSources && itemId && path[3] === DemoSegment.Capabilities) {
        const demo = demoOf(itemId);
        if (demo?.isUnloaded)
          return reply({
            contentSourceId: itemId,
            workTypes: [],
            configuration: {
              displayName: say('label.adapter.missing'),
              readinessType: ContentSourceReadinessType.Unavailable,
              message: say('label.adapter.missing_reason'),
              scopeSchema: {
                schema: ContentSourceScopeSchemaId,
                type: 'object',
                properties: { url: { type: 'string', format: 'uri' } },
                required: [],
              },
            },
          });
        return demo
          ? reply({
              contentSourceId: itemId,
              adapterKey: `demo-${demo.publisher.toLowerCase().replace(NonWordRuns, '-')}`,
              canScopeByPath: true,
              workTypes: ['capture', 'postPreviewCapture', 'refresh', 'check'],
              configuration: {
                displayName: demo.publisher,
                readinessType: ContentSourceReadinessType.Ready,
                message: say('demo.never_collects'),
                postView: { shouldShowPhotos: true, shouldShowSourceText: demo.publisher === 'Afisha' },
                scopeSchema: {
                  schema: ContentSourceScopeSchemaId,
                  type: 'object',
                  sections: demo.sections.map((section) => ({
                    label: say(section.label),
                    url: sectionUrl(demo, section.path),
                  })),
                },
              },
            })
          : missingSource(itemId);
      }
      if (resource === DemoResource.ContentSources) return reply(sources);
      if (resource === DemoResource.Pipelines && itemId && path[3] === DemoSegment.Stages) {
        const pipeline = pipelines.find((row) => row.id === itemId);
        if (!pipeline) return missingPipeline(itemId);
        const loaded = isAvailable(pipeline.contentSourceId);
        const section = sectionAt(pipeline.contentSourceId, pipeline.scope.url);
        return reply(
          (['postPreviewCapture', 'postFollowUpCapture', 'postContentProcessing'] as const).map((kind) => {
            const schedule = pipeline.schedules.find((row) => row.type === kind);
            return {
              type: kind,
              isAvailable: loaded && pipeline.status === PipelineStatus.Active,
              schedule,
              options:
                schedule?.stage ??
                {
                  postPreviewCapture: { batchSize: 5, walkType: 'new' as const },
                  postFollowUpCapture: { batchSize: 20, gapMs: 250, parallel: 4 },
                  postContentProcessing: { batchSize: 20 },
                }[kind],
              limits: DemoStageLimits[kind],
              operationKeys: operationKeysOf({ pipelineId: pipeline.id, type: kind }),
              ...(kind === WorkType.PostFollowUpCapture ? backlogOf(pipeline.id) : {}),
              ...(kind === WorkType.PostContentProcessing
                ? {
                    processorKeys: DemoProcessors,
                    processorLabels: Object.fromEntries(
                      DemoProcessors.map((key) => [key, say(`label.processors.${key}`)]),
                    ),
                  }
                : {}),
              ...(loaded && kind === WorkType.PostPreviewCapture && section
                ? { catalog: { label: say(section.label), url: pipeline.scope.url } }
                : {}),
              runs: runs.filter((run) => run.pipelineId === itemId && run.type === kind).map(served),
            };
          }),
        );
      }
      if (resource === DemoResource.Pipelines && itemId && path[3] === DemoSegment.Discoveries)
        return pipelines.some((pipeline) => pipeline.id === itemId)
          ? demoDiscoveriesPage(say, itemId, discoveries.get(itemId) ?? [], url.searchParams)
          : missingPipeline(itemId);
      if (resource === DemoResource.Pipelines) return reply(pipelines);
      if (resource === DemoResource.Posts && itemId && path[3] === DemoSegment.Revisions)
        return reply(revisions.get(itemId) ?? []);
      if (resource === DemoResource.Posts && itemId && path[3] === DemoSegment.Processing)
        return reply(processing.get(itemId) ?? []);
      if (resource === DemoResource.Posts && itemId) {
        const row = posts.find((item) => item.post.id === itemId);
        return row ? reply(row.post) : missing();
      }
      if (resource === DemoResource.Posts) return reply(posts.map((row) => row.post));
      if (resource === DemoResource.Hosts) return reply([]);
      if (resource === DemoResource.Runs) {
        if (itemId) {
          const row = runs.find((run) => run.id === itemId);
          if (!row) return demoProblem(say, 404, 'runs.not_found');
          if (path[3] !== DemoSegment.Audit && path[3] !== DemoSegment.Steps) return reply(served(row));
          const attempts = demoAttemptsOf(say, served(row), operationKeysOf(row), Date.now());
          if (path[3] === DemoSegment.Steps) return reply(demoStepsOf(attempts));
          const offset = Number(url.searchParams.get('offset') ?? 0);
          return reply(attempts.slice(offset, offset + Number(url.searchParams.get('limit') ?? attempts.length)));
        }
        const named = url.searchParams.getAll('pipelineId');
        const unknown = named.find((id) => !pipelines.some((pipeline) => pipeline.id === id));
        if (unknown) return missingPipeline(unknown);
        const visible = runs.filter((row) => !named.length || named.includes(row.pipelineId));
        // The newest `limit` runs of each pipeline, newest first over all, as `GET api/runs` answers.
        const limit = Number(url.searchParams.get('limit') ?? DefaultRunsLimit);
        visible.sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || b.id.localeCompare(a.id));
        const taken = new Map<string, number>();
        const newest = visible.filter((row) => {
          const count = (taken.get(row.pipelineId) ?? 0) + 1;
          taken.set(row.pipelineId, count);
          return count <= limit;
        });
        return reply(newest.map(served));
      }
      if (resource === DemoResource.Subscriptions && itemId && path[3] === DemoSegment.Events) {
        if (!subscriptions.some((row) => row.id === itemId)) return missing();
        const position = readDemoCursor(itemId, url.searchParams.get('cursor'));
        if (position === undefined) return demoProblem(say, 400, 'subscriptions.cursor_invalid');
        const log = deliveryLogs.get(itemId) ?? [];
        return reply({ data: log.slice(position), next: demoCursorOf(itemId, log.length), hasMore: false });
      }
      if (resource === DemoResource.Subscriptions)
        return reply(subscriptions.map((row) => withDemoLag(row, deliveryLogs.get(row.id) ?? [], readers.get(row.id))));
    }
    if (
      method === DemoHttpMethod.Post &&
      resource === DemoResource.ContentSources &&
      itemId &&
      path[3] === DemoSegment.Posts &&
      path[4] === DemoSegment.Query
    )
      return demoOf(itemId) ? reply(queryPosts(itemId, body)) : missingSource(itemId);
    if (
      method === DemoHttpMethod.Post &&
      resource === DemoResource.ContentSources &&
      itemId &&
      path[3] === DemoSegment.Processed &&
      path[4] === DemoSegment.Query
    )
      return demoOf(itemId) ? reply(queryProcessed(itemId, body)) : missingSource(itemId);
    if (
      method === DemoHttpMethod.Put &&
      resource === DemoResource.Settings &&
      itemId === DemoItem.ContentSourceImages
    ) {
      const asked = Array.isArray(body.postPresets) ? (body.postPresets as unknown[]) : [];
      imagePolicy = { ...imagePolicy, postPresets: imagePresets.filter((preset) => asked.includes(preset)) };
      return reply(imagePolicy);
    }
    if (
      method === DemoHttpMethod.Put &&
      resource === DemoResource.ContentSources &&
      itemId === DemoItem.Catalog &&
      path[3]
    ) {
      const key = decodeURIComponent(path[3]);
      const row = catalogRows.find((entry) => entry.key === key);
      return row
        ? reply(entryOf(switchCatalogEntry(row, body.isTurnedOn === true)))
        : demoProblem(say, 404, 'content_source_catalog.entry_not_found', { key });
    }
    if (
      method === DemoHttpMethod.Put &&
      resource === DemoResource.ContentSources &&
      itemId &&
      path[3] === DemoSegment.Reading
    ) {
      const host = health.get(itemId);
      if (!host) return missingSource(itemId);
      const next = { ...host, minDelayMs: Number(body.minDelayMs) };
      health.set(itemId, next);
      return reply(healthOf(itemId));
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Tenants) {
      const slug = String(body.slug).trim().toLowerCase();
      if (slug.length > TenantSlugMaxLength || !TenantSlug.test(slug))
        return demoFieldProblem(say, [{ property: 'slug', key: 'tenants.slug_malformed' }]);
      const row = { id: id(), slug, name: String(body.name), status: 'active', createdAtUtc: now() };
      tenants.push(row);
      return reply(row);
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Pipelines && !itemId) {
      const schedules = (body.schedules as DemoScheduleDeclaration[] | undefined) ?? [];
      const errors = pipelineScheduleErrors(schedules);
      if (errors.length) return demoFieldProblem(say, errors);
      const contentSourceId = String(body.contentSourceId);
      const section = sectionAt(contentSourceId, (body.scope as { url?: string } | undefined)?.url);
      const source = sources.find((item) => item.id === contentSourceId);
      const row: PipelineModel = {
        id: id(),
        contentSourceId,
        ...(typeof body.name === 'string'
          ? { name: body.name }
          : source && section
            ? { name: `${source.name} · ${section.name}` }
            : {}),
        status: 'active',
        isPinned: true,
        aiModeType: 'off',
        scopeKey: String((body.scope as { url?: string } | undefined)?.url ?? '*'),
        scope: { parameters: {}, ...(body.scope as Partial<PipelineModel['scope']>) },
        limits: { maxPages: 5 },
        steps: {},
        schedules: schedules.map((row) => ({ ...row, id: id() })),
        createdAtUtc: now(),
      };
      pipelines.push(row);
      return reply(row);
    }
    if (resource === DemoResource.Pipelines && itemId) {
      const index = pipelines.findIndex((row) => row.id === itemId);
      if (index < 0) return missingPipeline(itemId);
      if (method === DemoHttpMethod.Put && path[3] === DemoSegment.Stages) {
        const current = pipelines[index]!;
        const schedule = body as DemoScheduleDeclaration;
        const prior = current.schedules.find((row) => row.type === schedule.type);
        const isDisabled = schedule.stage?.isDisabled ?? prior?.stage?.isDisabled;
        const schedules = [
          ...current.schedules.filter((row) => row.type !== schedule.type),
          {
            ...schedule,
            id: prior?.id ?? id(),
            ...(schedule.stage && isDisabled !== undefined ? { stage: { ...schedule.stage, isDisabled } } : {}),
          },
        ];
        const errors = scheduleErrors(schedule);
        if (errors.length) return demoFieldProblem(say, errors);
        if (hasPathsConflict(schedules)) return demoProblem(say, 400, 'pipelines.schedule_paths_conflict');
        pipelines[index] = { ...current, schedules };
        return reply(true);
      }
      if (method === DemoHttpMethod.Put) {
        const limits = body.limits as { maxPages?: number } | undefined;
        const schedules = (body.schedules as DemoScheduleDeclaration[] | undefined) ?? [];
        const errors = pipelineScheduleErrors(schedules);
        if (errors.length) return demoFieldProblem(say, errors);
        pipelines[index] = {
          ...pipelines[index]!,
          ...(typeof body.name === 'string' ? { name: body.name } : {}),
          scope: body.scope as PipelineModel['scope'],
          schedules: schedules.map((row) => ({ ...row, id: id() })),
          ...(limits?.maxPages ? { limits: { ...pipelines[index]!.limits, maxPages: limits.maxPages } } : {}),
        };
        return reply(pipelines[index]);
      }
      if (method === DemoHttpMethod.Post && path[3] === DemoSegment.Pause) {
        const current = { ...pipelines[index]! };
        delete current.pauseReasonType;
        pipelines[index] = body.isPaused
          ? { ...current, status: 'paused', pauseReasonType: 'operator' }
          : { ...current, status: 'active' };
        return reply(pipelines[index]);
      }
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Runs && !itemId) {
      const pipeline = pipelines.find((row) => row.id === body.pipelineId);
      if (!pipeline) return missingPipeline(String(body.pipelineId));
      if (pipeline.status !== PipelineStatus.Active) return demoProblem(say, 409, 'pipelines.inactive');
      if (sources.find((row) => row.id === pipeline.contentSourceId)?.status !== ContentSourceStatus.Active)
        return demoProblem(say, 409, 'content_sources.unavailable');
      if (!isAvailable(pipeline.contentSourceId)) return demoProblem(say, 409, 'content_sources.package_not_loaded');
      if (pipeline.schedules.some((row) => row.type === body.type && row.stage?.isDisabled))
        return demoProblem(say, 409, 'pipelines.stage_disabled');
      const row: DemoRun = {
        id: id(),
        pipelineId: pipeline.id,
        type: (body.type ?? 'capture') as RunModel['type'],
        triggerType: 'manual',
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
      announceRun(row);
      execute(row);
      return reply(served(row));
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Runs && itemId && path[3] === DemoSegment.Cancel) {
      const row = runs.find((item) => item.id === itemId);
      if (!row) return demoProblem(say, 404, 'runs.not_found');
      updateRun(row, { status: RunStatus.Cancelled, finishedAtUtc: now() });
      return reply(served(row));
    }
    if (method === DemoHttpMethod.Post && resource === DemoResource.Subscriptions) {
      const asked = body as Pick<SubscriptionModel, 'tenantId' | 'pipelineId' | 'schema' | 'filterKey'> &
        Partial<Pick<SubscriptionModel, 'context'>>;
      const context = Object.entries(asked.context ?? {});
      const isHeld = subscriptions.some(
        (held) =>
          held.status !== SubscriptionStatus.Archived &&
          held.tenantId === asked.tenantId &&
          held.pipelineId === asked.pipelineId &&
          held.schema === asked.schema &&
          held.filterKey === asked.filterKey &&
          Object.keys(held.context).length === context.length &&
          context.every(([key, value]) => held.context[key] === value),
      );
      if (isHeld) return demoProblem(say, 409, 'subscriptions.channel_taken');
      const row: SubscriptionModel = {
        ...asked,
        id: id(),
        type: SubscriptionType.Channel,
        rules: [],
        modeType: 'pull',
        backfillModeType: 'none',
        status: 'active',
        context: Object.fromEntries(context),
        createdAtUtc: now(),
      };
      subscriptions.push(row);
      return reply(row);
    }
    return missing();
  };
  return createScfdClient({ fetch: transport, runFeed: runFeed.client });
}
