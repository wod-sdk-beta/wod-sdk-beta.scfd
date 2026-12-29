import {
  AiErrorKind,
  AiOutcome,
  PostStatus,
  type PostType,
  type CadenceType,
  type CursorPage,
  type SubjectCalendarEntryModel,
  type SubjectPostModel,
  type SubjectSummaryModel,
  type SubjectTimelineModel,
  type SubjectType,
  type OccurrenceModel,
  type ProcessedAnswerModel,
  type ProcessedAttemptModel,
  type ProcessedEvidenceModel,
  type ProcessedExtractionModel,
  type ProcessedPassModel,
  type ProcessedTagsModel,
  type ContentSourceProcessedPage,
  type ContentSourceProcessedPostDetailsModel,
  type ContentSourceProcessedPostModel,
  ExtractionStatus,
  AiFailureReasonType,
  ExtractionUseCaseType,
  PostTimeframeType,
  PostSubjectType,
  ProcessingPassType,
  SubjectRoleType,
  SubjectRouteConstants,
  type PostRerunStatusModel,
} from '@wod-sdk-beta/fe-scfd/contracts';
import type { DemoDomain, DemoSay } from './DemoTexts';

/** The demo page size when a query names none (items). @internal */
const DefaultPageLimit = 30;

/** The demo events read when the url names no limit (events). @internal */
const DefaultEventsLimit = 50;

/** How many older flats the subjects end with, so their list runs past two pages. @internal */
const OlderFlats = 240;

/** The characters of a year at the start of an ISO date. @internal */
const YearLength = 4;

/** The titles of the demo posts that carry an AI card, as the demo client seeds them. @internal */
export const DemoPostTitle = {
  FashionShowLine: 'Показ мод The Fashion Show Line 2026',
  AutumnShowroom: 'Autumn collections at a Tashkent showroom',
  FiveDesigners: 'Five local designers to follow',
  SeasonFabrics: 'A guide to the season’s fabrics',
  RishtanCeramics: 'Ceramics of Rishtan: a retrospective',
  TwoYearExhibition: 'Demo: Exhibition across two years',
  LastYearExhibition: 'Demo: One-day exhibition last year',
  PhotographyHall: 'Inside the new photography hall',
  MuseumThisMonth: 'What to see at the museum this month',
  RentalFlat: 'Сдаётся 2-комнатная квартира на Чиланзаре',
} as const;

/** The query value that says yes. @internal */
const TrueParam = 'true';

/** The characters a demo id drops. @internal */
const NonWordCharacters = /\W/g;

/** A demo source's post, as its Posts list shows it. */
export interface DemoPost {
  readonly postId: string;
  readonly title?: string;
  readonly type: PostType;
  readonly status?: PostStatus;
  readonly revision: number;
  readonly firstSeenAt: string;
  readonly postedAt?: string;
  readonly language?: string;
  readonly pipelineId?: string;
  readonly url?: string;
  readonly imageUrl?: string;
}

/** The attempts after which the service parks a failing pass. @internal */
const ParkingAttempts = 12;

/** A local day `offset` days from today, as `yyyy-MM-dd`. @internal */
function day(offset: number, years = 0) {
  const date = new Date();
  date.setDate(date.getDate() + offset);
  date.setFullYear(date.getFullYear() + years);
  const pad = (value: number) => String(value).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** An answer's provenance: who answered, the cost, latency and tokens the inference log recorded. @internal */
function answer(
  model: string,
  costMicroUsd: number,
  latencyMs: number,
  promptVersion: number,
  at: string,
  tokens?: readonly [input: number, output: number],
): ProcessedAnswerModel {
  const [provider, id] = model.split('/');
  return {
    provider,
    model: id,
    promptVersion,
    costMicroUsd,
    latencyMs,
    ...(tokens ? { inputTokens: tokens[0], outputTokens: tokens[1] } : {}),
    answeredAt: at,
  };
}

const Haiku = 'anthropic/claude-haiku-5-5';
const Mini = 'openai/gpt-5-mini';
const Flash = 'google/gemini-2.5-flash';

/** The AI's reading of each demo post, by title; a post missing here is not processed yet. @internal */
function readingOf(
  say: DemoSay,
  post: DemoPost,
): Pick<ContentSourceProcessedPostModel, 'tags' | 'extraction'> | undefined {
  const at = post.firstSeenAt;
  const tags = (value: Partial<ProcessedTagsModel> & Pick<ProcessedTagsModel, 'answer'>): ProcessedTagsModel => ({
    status: ExtractionStatus.Done,
    isParked: false,
    failureCount: 0,
    isCurrent: true,
    domains: [],
    topics: [],
    flags: [],
    ...value,
  });
  const domain = (key: DemoDomain, isPrimary = true) => ({ key, label: say(`label.domains.${key}`), isPrimary });
  const fashion = domain('style-fashion', false);
  switch (post.title) {
    case DemoPostTitle.FashionShowLine:
      return {
        tags: tags({
          subjectType: PostSubjectType.Event,
          domains: [domain('style-fashion/womens-fashion'), fashion],
          topics: ['fashion-show', 'runway', 'autumn-collections'],
          about: 'a runway show of Tashkent designers’ autumn collections',
          timeframeType: PostTimeframeType.Upcoming,
          titleEn: 'Fashion show: The Fashion Show Line 2026',
          confidence: 0.94,
          answer: answer(Haiku, 310, 1840, 2, at, [1240, 186]),
        }),
        extraction: {
          useCaseType: ExtractionUseCaseType.ExtractEvent,
          status: ExtractionStatus.Done,
          isParked: false,
          failureCount: 0,
          roleType: SubjectRoleType.Announcement,
          event: {
            name: 'The Fashion Show Line',
            originalName: 'The Fashion Show Line',
            editionLabel: '2026',
            occurrences: [{ starts: '2026-11-21T12:00', precisionLevel: 'minute', certaintyType: 'stated' }],
            venue: 'Youth Creativity Palace',
            city: 'Tashkent',
            country: 'UZ',
            formatType: 'runway',
            accessType: 'ticketed',
            prices: [{ amount: 150000, currency: 'UZS', label: 'entry' }],
            status: 'scheduled',
          },
          flags: [],
          answer: answer(Haiku, 1120, 2410, 3, at, [2380, 412]),
        },
      };
    case DemoPostTitle.AutumnShowroom:
      return {
        tags: tags({
          subjectType: PostSubjectType.Event,
          domains: [domain('style-fashion/designer-clothing'), fashion],
          topics: ['showroom', 'autumn-collections'],
          about: 'a showroom presents autumn collections',
          timeframeType: PostTimeframeType.Upcoming,
          confidence: 0.71,
          flags: [{ field: 'timeframe', reason: 'the post states no date', proposed: 'upcoming' }],
          answer: answer(Mini, 540, 3120, 2, at, [1190, 224]),
        }),
        extraction: {
          useCaseType: ExtractionUseCaseType.ExtractEvent,
          status: ExtractionStatus.Done,
          isParked: false,
          failureCount: 0,
          roleType: SubjectRoleType.Mention,
          event: {
            name: 'Autumn collections showroom',
            occurrences: [{ starts: day(10).slice(0, 7), precisionLevel: 'month', certaintyType: 'estimated' }],
            city: 'Tashkent',
            formatType: 'exhibition',
            accessType: 'free',
            prices: [],
            status: 'scheduled',
          },
          flags: [{ field: 'occurrences[0].starts', reason: 'estimated from the publication date', proposed: day(10) }],
          answer: answer(Mini, 1680, 4010, 3, at, [2410, 468]),
        },
      };
    case DemoPostTitle.FiveDesigners:
    case DemoPostTitle.SeasonFabrics:
      return {
        tags: tags({
          subjectType: PostSubjectType.None,
          domains: [fashion],
          topics: post.title === DemoPostTitle.FiveDesigners ? ['designers', 'local-brands'] : ['fabrics', 'textiles'],
          about:
            post.title === DemoPostTitle.FiveDesigners
              ? 'profiles of local fashion designers'
              : 'a guide to seasonal fabrics',
          timeframeType: PostTimeframeType.Evergreen,
          confidence: 0.88,
          answer: answer(Haiku, 270, 1290, 2, at, [1020, 142]),
        }),
      };
    case DemoPostTitle.RishtanCeramics:
      return {
        tags: tags({
          subjectType: PostSubjectType.Event,
          domains: [domain('hobbies-interests/arts-and-crafts')],
          topics: ['ceramics', 'rishtan', 'retrospective'],
          about: 'a retrospective of Rishtan ceramics',
          timeframeType: PostTimeframeType.Ongoing,
          titleEn: 'Ceramics of Rishtan: a retrospective',
          confidence: 0.9,
          answer: answer(Flash, 180, 1380, 2, at, [1110, 171]),
        }),
      };
    case DemoPostTitle.TwoYearExhibition:
      return {
        tags: tags({
          subjectType: PostSubjectType.Unsure,
          domains: [],
          topics: ['exhibition'],
          about: 'an exhibition across two years',
          timeframeType: PostTimeframeType.Unsure,
          confidence: 0.42,
          flags: [
            { field: 'subjectType', reason: 'unsure', proposed: 'event' },
            { field: 'domains', reason: 'unknown node', proposed: 'fine-art/installations' },
          ],
          answer: answer(Haiku, 290, 1730, 2, at, [1080, 158]),
        }),
      };
    case DemoPostTitle.LastYearExhibition:
      return {
        tags: tags({
          status: ExtractionStatus.Failed,
          errorType: AiFailureReasonType.BadRequest,
          isParked: true,
          failureCount: ParkingAttempts,
          answer: answer(Haiku, 0, 30000, 2, at),
        }),
      };
    case DemoPostTitle.PhotographyHall:
    case DemoPostTitle.MuseumThisMonth:
      return {
        tags: tags({
          subjectType: PostSubjectType.None,
          domains: [domain('hobbies-interests/arts-and-crafts/photography')],
          topics: ['museum', 'photography'],
          about: 'a guide to museum exhibitions',
          timeframeType: PostTimeframeType.Ongoing,
          confidence: 0.83,
          answer: answer(Haiku, 250, 1180, 2, at, [960, 131]),
        }),
      };
    case DemoPostTitle.RentalFlat:
      return {
        tags: tags({
          subjectType: PostSubjectType.Listing,
          topics: ['apartment', 'rent'],
          about: 'a two-room flat for rent by the month',
          titleEn: 'Two-room flat for rent in Chilanzar',
          confidence: 0.9,
          answer: answer(Haiku, 240, 1210, 2, at, [890, 120]),
        }),
      };
    default:
      return undefined;
  }
}

/** How many of the demo posts carry a tags answer, as the source overview's `processedCount` reads it. */
export function demoProcessedCount(say: DemoSay, posts: readonly DemoPost[]): number {
  return posts.filter((post) => readingOf(say, post) !== undefined).length;
}

/** The demo posts the AI passes read, each with its post fields and what the passes made of it. @internal */
function processedPostsOf(say: DemoSay, posts: readonly DemoPost[]): ContentSourceProcessedPostModel[] {
  return posts.flatMap((post): ContentSourceProcessedPostModel[] => {
    const reading = readingOf(say, post);
    return reading
      ? [
          {
            postId: post.postId,
            title: post.title ?? post.url ?? 'Untitled',
            url: post.url,
            revision: post.revision,
            firstSeenAt: post.firstSeenAt,
            type: post.type,
            status: post.status ?? PostStatus.Live,
            ...(post.postedAt ? { postedAt: post.postedAt } : {}),
            ...(post.language ? { language: post.language } : {}),
            ...(post.pipelineId ? { pipelineId: post.pipelineId } : {}),
            ...(post.imageUrl ? { imageUrl: post.imageUrl } : {}),
            ...reading,
          },
        ]
      : [];
  });
}

/**
 * Answers `GET api/content-sources/{id}/processed` over the demo posts: filters, then a cursor page of the given size.
 */
export function demoProcessedPage(
  say: DemoSay,
  posts: readonly DemoPost[],
  params: URLSearchParams,
): Pick<ContentSourceProcessedPage, 'items' | 'nextCursor' | 'total'> {
  const items = processedPostsOf(say, posts);
  const type = params.get('subjectType');
  const extracted = params.get('extracted');
  const hasExtraction = (post: ContentSourceProcessedPostModel) =>
    (post.extraction as ProcessedExtractionModel | undefined)?.status === ExtractionStatus.Done;
  const matches = items.filter(
    (post) =>
      (!type || post.tags.subjectType === type) && (!extracted || hasExtraction(post) === (extracted === TrueParam)),
  );
  const offset = Number(params.get('cursor') ?? 0);
  const limit = Number(params.get('limit') ?? DefaultPageLimit);
  const end = offset + limit;
  return {
    items: matches.slice(offset, end),
    ...(end < matches.length ? { nextCursor: String(end) } : {}),
    total: matches.length,
  };
}

/** The quotes the demo's extraction answers keep behind their fields, by post title. @internal */
function evidenceOf(post: ContentSourceProcessedPostModel): ProcessedEvidenceModel[] {
  switch (post.title) {
    case DemoPostTitle.FashionShowLine:
      return [
        {
          field: 'occurrences[0]',
          certaintyType: 'stated',
          quotes: ['Показ состоится 21 ноября в 12:00 во Дворце творчества молодёжи'],
        },
        { field: 'prices[0]', quotes: ['Билеты на показ — от 150 000 сум'] },
        {
          field: 'registration.deadline',
          value: day(5),
          quotes: ['Регистрация гостей открыта до конца этой недели'],
        },
      ];
    case DemoPostTitle.AutumnShowroom:
      return [
        {
          field: 'occurrences[0]',
          certaintyType: 'estimated',
          quotes: ['the autumn collections go on show in a few weeks'],
        },
      ];
    default:
      return [];
  }
}

/** A stable inference id for a demo answer, so the page's run column reads like the host's. @internal */
function runIdOf(postId: string, pass: number) {
  return `${postId.replace(NonWordCharacters, '').slice(-8).padStart(8, '0')}-0000-4000-8000-${String(pass).padStart(12, '0')}`;
}

/** A pass's calls as the inference log keeps them: the final one and, with `failedId`, a rate-limited one. @internal */
function attemptsOf(answer: ProcessedAnswerModel, finalId: string, failedId?: string): ProcessedAttemptModel[] {
  if (answer.rule || !answer.provider || !answer.model) return [];
  const answered = Date.parse(answer.answeredAt);
  const latencyMs = answer.latencyMs ?? 0;
  const call = {
    provider: answer.provider,
    model: answer.model,
    promptVersion: answer.promptVersion ?? 1,
    isPriced: true,
  };
  const final: ProcessedAttemptModel = {
    ...call,
    id: finalId,
    atUtc: new Date(answered - latencyMs).toISOString(),
    attempt: 1,
    outcome: AiOutcome.Succeeded,
    costMicroUsd: answer.costMicroUsd ?? 0,
    latencyMs,
    inputTokens: answer.inputTokens ?? 0,
    outputTokens: answer.outputTokens ?? 0,
  };
  if (!failedId) return [final];
  const failed: ProcessedAttemptModel = {
    ...call,
    id: failedId,
    atUtc: new Date(answered - latencyMs - 120_000).toISOString(),
    attempt: 1,
    outcome: AiOutcome.Failed,
    errorKind: AiErrorKind.RateLimited,
    error: 'The provider answered 429: too many requests.',
    costMicroUsd: Math.round((answer.costMicroUsd ?? 0) * 0.4),
    latencyMs: 30_000,
    inputTokens: answer.inputTokens ?? 0,
    outputTokens: 0,
  };
  return [failed, final];
}

/**
 * Answers `GET api/content-sources/{id}/processed/{postId}`: the post, the quotes behind its extraction and each pass.
 */
export function demoProcessedPost(
  say: DemoSay,
  posts: readonly DemoPost[],
  postId: string,
): ContentSourceProcessedPostDetailsModel | undefined {
  const post = processedPostsOf(say, posts).find((item) => item.postId === postId);
  if (!post) return undefined;
  const tagsId = runIdOf(post.postId, 1);
  const extractionId = runIdOf(post.postId, 2);
  const passes: ProcessedPassModel[] = [
    {
      passType: ProcessingPassType.PostTags,
      status: post.tags.status,
      ...(post.tags.errorType ? { errorType: post.tags.errorType } : {}),
      isParked: post.tags.isParked,
      failureCount: post.tags.failureCount,
      inferenceId: tagsId,
      answer: post.tags.answer,
      // The tags pass hit a rate limit once, so the page shows a previous attempt beside the final one.
      attempts: attemptsOf(post.tags.answer, tagsId, runIdOf(post.postId, 3)),
    },
    ...(post.extraction
      ? [
          {
            passType: post.extraction.useCaseType,
            status: post.extraction.status,
            ...(post.extraction.errorType ? { errorType: post.extraction.errorType } : {}),
            isParked: post.extraction.isParked,
            failureCount: post.extraction.failureCount,
            inferenceId: extractionId,
            answer: post.extraction.answer,
            attempts: attemptsOf(post.extraction.answer, extractionId),
          },
        ]
      : []),
  ];
  return { post, evidence: post.extraction?.status === ExtractionStatus.Done ? evidenceOf(post) : [], passes };
}

/**
 * A re-run of the tags pass over the demo posts, as `GET api/processing/reruns/{runId}` answers it, with the posts whose
 * tags pass is parked. The console reads no re-run yet.
 */
export function demoRerunStatus(say: DemoSay, posts: readonly DemoPost[]): PostRerunStatusModel {
  const processed = processedPostsOf(say, posts);
  const parkedPosts = processed.flatMap(({ postId, tags }) =>
    tags.isParked && tags.errorType ? [{ postId, failureCount: tags.failureCount, reason: tags.errorType }] : [],
  );
  const progress = { waiting: 0, running: 0, retrying: 0, errors: {}, parked: parkedPosts.length, parkedPosts };
  const counts = { queued: processed.length, skipped: 0, manual: 0, inFlight: 0, notEligible: 0, refused: 0 };

  return {
    runId: '00000000-0000-4000-8000-000000009000',
    scope: 'all',
    useCases: [ProcessingPassType.PostTags],
    createdAtUtc: processed[0]?.firstSeenAt ?? new Date().toISOString(),
    requested: { [ProcessingPassType.PostTags]: { ...counts, costBasis: 0 } },
    remaining: parkedPosts.length ? { [ProcessingPassType.PostTags]: progress } : {},
    isDone: !parkedPosts.length,
  };
}

/** One synthetic subject with its occurrences and posts, the years and counts derived. @internal */
interface DemoSubject {
  readonly id: string;
  readonly subjectType: SubjectType;
  readonly name: string;
  readonly aliases: readonly string[];
  readonly primaryDomain: DemoDomain;
  readonly cadence: CadenceType;
  readonly cadenceConfidence: number;
  readonly occurrences: readonly OccurrenceModel[];
  readonly posts: readonly SubjectPostModel[];
  /** When the last of its posts was found gone from its source. */
  readonly goneAtUtc?: string;
}

/** The demo's subjects, dated around today so the calendar always has a next run to show. */
export function demoSubjects(say: DemoSay, afishaId: string, posts: readonly DemoPost[], fixed: (n: number) => string) {
  const telegram = fixed(201);
  const uzexpo = fixed(205);
  const byTitle = (title: string) => posts.find((post) => post.title === title);
  const occurrence = (
    n: number,
    starts: string,
    status: OccurrenceModel['status'],
    more: Partial<OccurrenceModel> = {},
  ): OccurrenceModel => ({
    id: fixed(n),
    label: starts.slice(0, YearLength),
    starts,
    precisionLevel: 'day',
    certaintyType: 'stated',
    status,
    ...more,
  });
  const post = (
    n: number,
    role: SubjectPostModel['roleType'],
    year: number,
    title: string,
    contentSourceId: string,
    contentSource: string,
    postedAt: string,
    more: Partial<SubjectPostModel> = {},
  ): SubjectPostModel => ({
    postId: fixed(n),
    roleType: role,
    updates: [],
    year,
    title,
    contentSourceId,
    contentSource,
    postedAt,
    firstSeenAtUtc: `${postedAt}T09:00:00Z`,
    boundAtUtc: `${postedAt}T09:05:00Z`,
    ...more,
  });
  const year = (offset: number) => Number(day(0, offset).slice(0, YearLength));
  const show = byTitle('Показ мод The Fashion Show Line 2026');
  const showroom = byTitle('Autumn collections at a Tashkent showroom');
  const ceramics = byTitle('Ceramics of Rishtan: a retrospective');
  const thisRun = day(2);
  const subjects: DemoSubject[] = [
    {
      id: fixed(900),
      subjectType: 'event',
      name: 'Tashkent Fashion Week',
      aliases: ['Ташкентская неделя моды', 'Toshkent moda haftaligi'],
      primaryDomain: 'style-fashion/womens-fashion',
      cadence: 'annual',
      cadenceConfidence: 0.86,
      occurrences: [
        occurrence(910, day(2, -3), 'held', {
          ends: day(4, -3),
          place: { venue: 'Hilton', city: 'Tashkent', country: 'UZ' },
        }),
        occurrence(911, day(-1, -2), 'held', {
          ends: day(1, -2),
          place: { venue: 'Hilton', city: 'Tashkent', country: 'UZ' },
        }),
        occurrence(912, day(5, -1), 'held', {
          ends: day(7, -1),
          place: { venue: 'Youth Creativity Palace', city: 'Tashkent', country: 'UZ' },
        }),
        occurrence(913, thisRun, 'scheduled', {
          ends: day(4),
          place: { venue: 'Youth Creativity Palace', city: 'Tashkent', country: 'UZ' },
        }),
        occurrence(914, day(2, 1), 'scheduled', { certaintyType: 'estimated', isPredicted: true }),
      ],
      posts: [
        ...(show
          ? [
              post(0, 'announcement', year(0), show.title!, afishaId, 'Afisha.uz', day(-36), {
                postId: show.postId,
                occurrenceId: fixed(913),
              }),
            ]
          : []),
        ...(showroom
          ? [
              post(0, 'mention', year(0), showroom.title!, afishaId, 'Afisha.uz', day(-2), {
                postId: showroom.postId,
                occurrenceId: fixed(913),
              }),
            ]
          : []),
        post(
          920,
          'update',
          year(0),
          'Неделя моды переносится в Дворец творчества',
          telegram,
          'Afisha Telegram',
          day(-12),
          {
            updates: ['place'],
            occurrenceId: fixed(913),
          },
        ),
        post(921, 'report', year(-1), 'Итоги Tashkent Fashion Week', telegram, 'Afisha Telegram', day(9, -1), {
          occurrenceId: fixed(912),
        }),
        post(922, 'announcement', year(-1), 'Tashkent Fashion Week returns', afishaId, 'Afisha.uz', day(-40, -1), {
          occurrenceId: fixed(912),
        }),
        post(923, 'announcement', year(-2), 'Moda haftaligi boshlanmoqda', telegram, 'Afisha Telegram', day(-30, -2), {
          occurrenceId: fixed(911),
        }),
        post(924, 'report', year(-3), 'Fashion week: the collections', afishaId, 'Afisha.uz', day(6, -3), {
          occurrenceId: fixed(910),
        }),
      ],
    },
    {
      id: fixed(901),
      subjectType: 'event',
      name: 'Uzbekistan Textile Expo',
      aliases: ['Textile Expo Uzbekistan', 'Текстиль Экспо'],
      primaryDomain: 'style-fashion',
      cadence: 'annual',
      cadenceConfidence: 0.74,
      occurrences: [
        occurrence(930, day(-310), 'held', {
          ends: day(-308),
          place: { venue: 'Uzexpocentre', city: 'Tashkent', country: 'UZ' },
        }),
        occurrence(931, day(-310, -1), 'held', { place: { venue: 'Uzexpocentre', city: 'Tashkent', country: 'UZ' } }),
        occurrence(932, day(55), 'scheduled', { certaintyType: 'estimated', isPredicted: true }),
      ],
      posts: [
        post(
          940,
          'announcement',
          Number(day(-310).slice(0, YearLength)),
          'Textile Expo: exhibitor registration open',
          uzexpo,
          'uzexpocentre.uz',
          day(-340),
          {
            occurrenceId: fixed(930),
          },
        ),
        post(
          941,
          'report',
          Number(day(-305).slice(0, YearLength)),
          'Textile Expo closes with 240 exhibitors',
          uzexpo,
          'uzexpocentre.uz',
          day(-305),
          {
            occurrenceId: fixed(930),
          },
        ),
        post(
          942,
          'report',
          Number(day(-305, -1).slice(0, YearLength)),
          'Textile Expo: the first edition in review',
          uzexpo,
          'uzexpocentre.uz',
          day(-305, -1),
          {
            occurrenceId: fixed(931),
          },
        ),
      ],
    },
    {
      id: fixed(902),
      subjectType: 'event',
      name: 'Rishtan Ceramics Festival',
      aliases: ['Риштанский фестиваль керамики'],
      primaryDomain: 'hobbies-interests/arts-and-crafts',
      cadence: 'irregular',
      cadenceConfidence: 0,
      occurrences: [
        occurrence(950, day(-200, -1), 'held', { place: { city: 'Rishtan', country: 'UZ' } }),
        occurrence(951, day(120), 'scheduled', { ends: day(123), place: { city: 'Rishtan', country: 'UZ' } }),
      ],
      posts: [
        ...(ceramics
          ? [post(0, 'mention', year(0), ceramics.title!, afishaId, 'Afisha.uz', day(-3), { postId: ceramics.postId })]
          : []),
        post(
          960,
          'announcement',
          year(0),
          'Rishtan ceramics festival dates announced',
          telegram,
          'Afisha Telegram',
          day(-15),
          {
            occurrenceId: fixed(951),
          },
        ),
      ],
    },
    {
      id: fixed(903),
      subjectType: 'listing',
      name: '2-room flat, Chilonzor 9',
      aliases: ['2 xonali kvartira, Chilonzor 9-kvartal'],
      primaryDomain: 'real-estate/apartments',
      cadence: 'unknown',
      cadenceConfidence: 0,
      occurrences: [],
      posts: [
        post(970, 'announcement', year(0), '2 xonali kvartira ijaraga, Chilonzor', fixed(211), 'olx.uz', day(-9)),
        post(971, 'update', year(0), '2 xonali kvartira ijaraga — narx tushdi', fixed(211), 'olx.uz', day(-4), {
          updates: ['price'],
        }),
      ],
      goneAtUtc: `${day(-1)}T09:00:00Z`,
    },
    ...Array.from({ length: OlderFlats }, (_, index): DemoSubject => {
      const [rooms, block, seen] = [1 + (index % 4), 1 + (index % 23), day(-400 - index)];
      const seenYear = Number(seen.slice(0, YearLength));
      const title = `${rooms} xonali kvartira ijaraga, Chilonzor ${block}`;
      return {
        id: fixed(90_000 + index),
        subjectType: 'listing',
        name: `${rooms}-room flat, Chilonzor ${block}`,
        aliases: [],
        primaryDomain: 'real-estate/apartments',
        cadence: 'unknown',
        cadenceConfidence: 0,
        occurrences: [],
        posts: [post(91_000 + index, 'announcement', seenYear, title, fixed(211), 'olx.uz', seen)],
      };
    }),
  ];

  /** Every year an occurrence has a day in. */
  const yearsHeld = ({ starts, ends = starts }: OccurrenceModel) => {
    const [first, last] = [starts, ends].map((date) => Number(date.slice(0, YearLength))) as [number, number];
    return Array.from({ length: last - first + 1 }, (_, index) => first + index);
  };
  /** The years a post is about: its occurrence's, else its own. */
  const yearsAbout = (subject: DemoSubject, post: SubjectPostModel) => {
    const held = subject.occurrences.find((row) => row.id === post.occurrenceId);
    return held ? yearsHeld(held) : [post.year];
  };
  function summary(subject: DemoSubject, score?: number): SubjectSummaryModel {
    const years = [
      ...new Set([
        ...subject.occurrences.flatMap(yearsHeld),
        ...subject.posts.flatMap((row) => yearsAbout(subject, row)),
      ]),
    ].sort();
    const predicted = subject.occurrences.find((row) => row.isPredicted);
    return {
      id: subject.id,
      subjectType: subject.subjectType,
      name: subject.name,
      aliases: subject.aliases,
      primaryDomain: subject.primaryDomain,
      primaryDomainLabel: say(`label.domains.${subject.primaryDomain}`),
      status: 'active',
      cadenceType: subject.cadence,
      ...(score !== undefined ? { score } : {}),
      years: years.map((value) => ({
        year: value,
        occurrences: subject.occurrences.filter((row) => !row.isPredicted && yearsHeld(row).includes(value)).length,
        isPredicted: subject.occurrences.some((row) => row.isPredicted && yearsHeld(row).includes(value)),
        posts: subject.posts.filter((row) => yearsAbout(subject, row).includes(value)).length,
      })),
      ...(predicted ? { predicted: predicted.starts } : {}),
      occurrences: subject.occurrences.filter((row) => !row.isPredicted).length,
      posts: subject.posts.length,
      contentSources: new Set(subject.posts.map((row) => row.contentSourceId)).size,
      lastSeenAtUtc:
        subject.posts
          .map((row) => row.boundAtUtc)
          .sort()
          .at(-1) ?? new Date().toISOString(),
      ...(subject.goneAtUtc ? { goneAtUtc: subject.goneAtUtc } : {}),
    };
  }

  return {
    search(params: URLSearchParams): CursorPage<SubjectSummaryModel> {
      const q = params.get('q')?.trim().toLowerCase();
      const year = params.get('year');
      const type = params.get('type');
      const domain = params.get('domain');
      const hits = subjects
        .filter((subject) => !type || subject.subjectType === type)
        .filter(
          (subject) => !domain || subject.primaryDomain === domain || subject.primaryDomain.startsWith(`${domain}/`),
        )
        .flatMap((subject) => {
          if (!q) return [summary(subject)];
          const hit = [subject.name, ...subject.aliases].some((name) => name.toLowerCase().includes(q));
          return hit ? [summary(subject, 0.82)] : [];
        })
        .filter((hit) => !year || hit.years.some((row) => String(row.year) === year));
      const offset = Number(params.get('cursor') || 0);
      const end = offset + Number(params.get('limit') ?? SubjectRouteConstants.defaultSearchLimit);
      // A search by name is one page of the best matches.
      return { data: hits.slice(offset, end), next: q ? '' : String(end), hasMore: !q && end < hits.length };
    },
    get(subjectId: string): SubjectTimelineModel | undefined {
      const subject = subjects.find((row) => row.id === subjectId);
      if (!subject) return undefined;
      const head = summary(subject);
      return {
        id: subject.id,
        subjectType: subject.subjectType,
        name: subject.name,
        aliases: subject.aliases,
        primaryDomain: subject.primaryDomain,
        primaryDomainLabel: say(`label.domains.${subject.primaryDomain}`),
        status: 'active',
        cadenceType: subject.cadence,
        cadenceConfidence: subject.cadenceConfidence,
        firstSeenAtUtc: subject.posts.map((row) => row.boundAtUtc).sort()[0] ?? head.lastSeenAtUtc,
        lastSeenAtUtc: head.lastSeenAtUtc,
        posts: head.posts,
        contentSources: head.contentSources,
        ...(head.goneAtUtc ? { goneAtUtc: head.goneAtUtc } : {}),
        years: head.years.map((row) => ({
          year: row.year,
          occurrences: subject.occurrences.filter((item) => yearsHeld(item).includes(row.year)),
          posts: row.posts,
        })),
      };
    },
    posts(subjectId: string, params: URLSearchParams) {
      const subject = subjects.find((row) => row.id === subjectId);
      if (!subject) return undefined;
      const year = params.get('year');
      const rows = [...subject.posts]
        .filter((row) => !year || yearsAbout(subject, row).includes(Number(year)))
        .sort((a, b) => (b.postedAt ?? '').localeCompare(a.postedAt ?? ''));
      const offset = Number(params.get('cursor') || 0);
      const limit = Number(params.get('limit') ?? DefaultEventsLimit);
      return {
        data: rows.slice(offset, offset + limit),
        next: String(offset + limit),
        hasMore: offset + limit < rows.length,
      };
    },
    calendar(params: URLSearchParams): SubjectCalendarEntryModel[] {
      const from = params.get('from') ?? day(0);
      const to = params.get('to') ?? day(365);
      const type = params.get('type');
      return subjects
        .filter((subject) => !type || subject.subjectType === type)
        .flatMap((subject) =>
          subject.occurrences
            .filter((row) => (row.ends ?? row.starts) >= from && row.starts <= to)
            .map((row) => ({
              subjectId: subject.id,
              subjectType: subject.subjectType,
              name: subject.name,
              primaryDomain: subject.primaryDomain,
              cadenceType: subject.cadence,
              occurrence: row,
              posts: subject.posts.filter((item) => item.occurrenceId === row.id).length,
            })),
        )
        .sort((a, b) => a.occurrence.starts.localeCompare(b.occurrence.starts));
    },
  };
}
