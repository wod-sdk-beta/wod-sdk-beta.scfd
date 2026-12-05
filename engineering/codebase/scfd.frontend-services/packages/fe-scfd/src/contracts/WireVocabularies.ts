/** Defines how far an extraction got. */
export const ExtractionStatus = {
  /** Refers to the done status. */
  Done: 'done',
  /** Refers to the failed status. */
  Failed: 'failed',
  /** Refers to a pass that could not be made. */
  Unavailable: 'unavailable',
} as const;

export type ExtractionStatus = (typeof ExtractionStatus)[keyof typeof ExtractionStatus];

/** Defines which extraction a model ran. */
export const ExtractionUseCase = {
  /** Refers to the extract-event case. */
  ExtractEvent: 'extract-event',
  /** Refers to the extract-listing case. */
  ExtractListing: 'extract-listing',
} as const;

export type ExtractionUseCase = (typeof ExtractionUseCase)[keyof typeof ExtractionUseCase];

/** Defines the model pass over a post. */
export const ProcessingPass = {
  /** Refers to the tagging pass. */
  PostTags: 'post-tags',
  /** Refers to the event extraction. */
  ExtractEvent: 'extract-event',
  /** Refers to the listing extraction. */
  ExtractListing: 'extract-listing',
} as const;

export type ProcessingPass = (typeof ProcessingPass)[keyof typeof ProcessingPass];

/** Defines when a post's subject happens relative to its publication. */
export const PostTimeframe = {
  /** Refers to a subject still to come. */
  Upcoming: 'upcoming',
  /** Refers to a subject under way. */
  Ongoing: 'ongoing',
  /** Refers to a subject that is over. */
  Past: 'past',
  /** Refers to a subject with no date. */
  Evergreen: 'evergreen',
  /** Refers to a timeframe the model could not tell. */
  Unsure: 'unsure',
} as const;

export type PostTimeframe = (typeof PostTimeframe)[keyof typeof PostTimeframe];

/** Defines why a model pass has no answer. */
export const AiFailureReason = {
  /** Refers to the schema invalid reason. */
  SchemaInvalid: 'schemaInvalid',
  /** Refers to the refused reason. */
  Refused: 'refused',
  /** Refers to the not configured reason. */
  NotConfigured: 'notConfigured',
  /** Refers to the unauthorized reason. */
  Unauthorized: 'unauthorized',
  /** Refers to the rate limited reason. */
  RateLimited: 'rateLimited',
  /** Refers to the timeout reason. */
  Timeout: 'timeout',
  /** Refers to the network reason. */
  Network: 'network',
  /** Refers to the provider unavailable reason. */
  ProviderUnavailable: 'providerUnavailable',
  /** Refers to the bad request reason. */
  BadRequest: 'badRequest',
  /** Refers to the provider failed reason. */
  ProviderFailed: 'providerFailed',
  /** Refers to the ai unavailable reason. */
  AiUnavailable: 'aiUnavailable',
  /** Refers to the no model reason. */
  NoModel: 'noModel',
  /** Refers to the budget exhausted reason. */
  BudgetExhausted: 'budgetExhausted',
  /** Refers to the use case missing reason. */
  UseCaseMissing: 'useCaseMissing',
  /** Refers to the use case incompatible reason. */
  UseCaseIncompatible: 'useCaseIncompatible',
  /** Refers to the prompt unavailable reason. */
  PromptUnavailable: 'promptUnavailable',
  /** Refers to the answer invalid reason. */
  AnswerInvalid: 'answerInvalid',
} as const;

export type AiFailureReason = (typeof AiFailureReason)[keyof typeof AiFailureReason];

/** Defines how sure a stated fact is. */
export const Certainty = {
  /** Refers to the stated certainty. */
  Stated: 'stated',
  /** Refers to the estimated certainty. */
  Estimated: 'estimated',
  /** Refers to the present certainty. */
  Present: 'present',
  /** Refers to the absent certainty. */
  Absent: 'absent',
  /** Refers to the conflict certainty. */
  Conflict: 'conflict',
} as const;

export type Certainty = (typeof Certainty)[keyof typeof Certainty];

/** Defines how exactly a date is known. */
export const DatePrecision = {
  /** Refers to the year precision. */
  Year: 'year',
  /** Refers to the month precision. */
  Month: 'month',
  /** Refers to the day precision. */
  Day: 'day',
  /** Refers to the hour precision. */
  Hour: 'hour',
  /** Refers to the minute precision. */
  Minute: 'minute',
  /** Refers to the second precision. */
  Second: 'second',
} as const;

export type DatePrecision = (typeof DatePrecision)[keyof typeof DatePrecision];

/** Defines whether a date is stated by the post or estimated from it, as the be contract's `DateCertainty` names it. */
export const DateCertainty = {
  /** Refers to a date the post states. */
  Stated: 'stated',
  /** Refers to a date estimated from the post. */
  Estimated: 'estimated',
} as const;

export type DateCertainty = (typeof DateCertainty)[keyof typeof DateCertainty];

/** Defines how often an event runs, as the be subject module's `SubjectConstants.Cadences` names it. */
export const Cadence = {
  /** Refers to an event that runs once a year. */
  Annual: 'annual',
  /** Refers to an event that runs twice a year. */
  Semiannual: 'semiannual',
  /** Refers to an event that runs every three months. */
  Quarterly: 'quarterly',
  /** Refers to an event that runs every month. */
  Monthly: 'monthly',
  /** Refers to an event whose runs follow no period. */
  Irregular: 'irregular',
  /** Refers to an event with too few runs to tell. */
  Unknown: 'unknown',
} as const;

export type Cadence = (typeof Cadence)[keyof typeof Cadence];

/** Defines what a listing offers. */
export const OfferType = {
  /** Refers to the rent type. */
  Rent: 'rent',
  /** Refers to the sale type. */
  Sale: 'sale',
  /** Refers to the exchange type. */
  Exchange: 'exchange',
  /** Refers to the rent-or-sale type. */
  RentOrSale: 'rent-or-sale',
  /** Refers to the rent-to-own type. */
  RentToOwn: 'rent-to-own',
} as const;

export type OfferType = (typeof OfferType)[keyof typeof OfferType];

/** Defines what kind of property a listing offers. */
export const PropertyKind = {
  /** Refers to the apartment kind. */
  Apartment: 'apartment',
  /** Refers to the house kind. */
  House: 'house',
  /** Refers to the room kind. */
  Room: 'room',
  /** Refers to the townhouse kind. */
  Townhouse: 'townhouse',
  /** Refers to the cottage kind. */
  Cottage: 'cottage',
  /** Refers to the villa kind. */
  Villa: 'villa',
  /** Refers to the land kind. */
  Land: 'land',
  /** Refers to the office kind. */
  Office: 'office',
  /** Refers to the retail kind. */
  Retail: 'retail',
  /** Refers to the warehouse kind. */
  Warehouse: 'warehouse',
  /** Refers to the parking kind. */
  Parking: 'parking',
  /** Refers to the other kind. */
  Other: 'other',
} as const;

export type PropertyKind = (typeof PropertyKind)[keyof typeof PropertyKind];

/** Defines what a listing price is counted per. */
export const PriceBasis = {
  /** Refers to the per-square-meter basis. */
  PerSquareMeter: 'per-square-meter',
} as const;

export type PriceBasis = (typeof PriceBasis)[keyof typeof PriceBasis];

/** Defines what a listed space is used for. */
export const SpaceUse = {
  /** Refers to the commercial use. */
  Commercial: 'commercial',
  /** Refers to the mixed use. */
  Mixed: 'mixed',
} as const;

export type SpaceUse = (typeof SpaceUse)[keyof typeof SpaceUse];

/** Defines the kind of a commercial space. */
export const CommercialKind = {
  /** Refers to the food-service kind. */
  FoodService: 'food-service',
} as const;

export type CommercialKind = (typeof CommercialKind)[keyof typeof CommercialKind];

/** Defines how an event is entered. */
export const AccessKind = {
  /** Refers to the free kind. */
  Free: 'free',
  /** Refers to the ticketed kind. */
  Ticketed: 'ticketed',
  /** Refers to the unknown kind. */
  Unknown: 'unknown',
} as const;

export type AccessKind = (typeof AccessKind)[keyof typeof AccessKind];

/** Defines where an event occurrence stands. */
export const OccurrenceStatus = {
  /** Refers to the scheduled status. */
  Scheduled: 'scheduled',
  /** Refers to the cancelled status. */
  Cancelled: 'cancelled',
  /** Refers to the postponed status. */
  Postponed: 'postponed',
  /** Refers to the held status. */
  Held: 'held',
  /** Refers to the unknown status. */
  Unknown: 'unknown',
} as const;

export type OccurrenceStatus = (typeof OccurrenceStatus)[keyof typeof OccurrenceStatus];

/** Defines where a subject stands. */
export const SubjectStatus = {
  /** Refers to the active status. */
  Active: 'active',
  /** Refers to the sold status. */
  Sold: 'sold',
  /** Refers to the withdrawn status. */
  Withdrawn: 'withdrawn',
} as const;

export type SubjectStatus = (typeof SubjectStatus)[keyof typeof SubjectStatus];

/** Defines what a post link is for. */
export const LinkRole = {
  /** Refers to the primary role. */
  Primary: 'primary',
  /** Refers to the alternate role. */
  Alternate: 'alternate',
  /** Refers to the copy role. */
  Copy: 'copy',
  /** Refers to the part role. */
  Part: 'part',
  /** Refers to the reply role. */
  Reply: 'reply',
} as const;

export type LinkRole = (typeof LinkRole)[keyof typeof LinkRole];

/** Defines the kind of a post media item. */
export const MediaKind = {
  /** Refers to the image kind. */
  Image: 'image',
  /** Refers to the video kind. */
  Video: 'video',
  /** Refers to the document kind. */
  Document: 'document',
  /** Refers to the thumbnail kind. */
  Thumbnail: 'thumbnail',
} as const;

export type MediaKind = (typeof MediaKind)[keyof typeof MediaKind];

/** Defines the kind of a location mention. */
export const MentionKind = {
  /** Refers to the venue kind. */
  Venue: 'venue',
  /** Refers to the city kind. */
  City: 'city',
  /** Refers to the region kind. */
  Region: 'region',
  /** Refers to the district kind. */
  District: 'district',
  /** Refers to the street kind. */
  Street: 'street',
  /** Refers to the address kind. */
  Address: 'address',
} as const;

export type MentionKind = (typeof MentionKind)[keyof typeof MentionKind];

/** Defines how a subscription gets its posts. */
export const SubscriptionMode = {
  /** Refers to the pull mode. */
  Pull: 'pull',
  /** Refers to the webhook mode. */
  Webhook: 'webhook',
  /** Refers to the mode that pushes and keeps a pull cursor. */
  Both: 'both',
} as const;

export type SubscriptionMode = (typeof SubscriptionMode)[keyof typeof SubscriptionMode];

/** Defines how a source read ended, mirroring the backend `FetchOutcome`. */
export const FetchOutcome = {
  /** Refers to a read that succeeded. */
  Ok: 'ok',
  /** Refers to a page that no longer exists. */
  Gone: 'gone',
  /** Refers to a page the host's robots.txt disallows. */
  RobotsDisallowed: 'robotsDisallowed',
  /** Refers to a page the host restricts. */
  Restricted: 'restricted',
  /** Refers to a bot check in place of the content. */
  Challenge: 'challenge',
  /** Refers to a waiting room in front of the content. */
  WaitingRoom: 'waitingRoom',
  /** Refers to a read the host blocked. */
  Blocked: 'blocked',
  /** Refers to a read the host rate limited. */
  RateLimited: 'rateLimited',
  /** Refers to a page that needs a browser to render. */
  RenderRequired: 'renderRequired',
  /** Refers to a read that failed on the network. */
  NetworkError: 'networkError',
  /** Refers to a read that timed out. */
  FetchTimeout: 'fetchTimeout',
  /** Refers to a read the host answered with an error status. */
  HttpError: 'httpError',
  /** Refers to an answer that is not the content expected. */
  UnexpectedContent: 'unexpectedContent',
  /** Refers to an answer over the size limit. */
  ResponseTooLarge: 'responseTooLarge',
  /** Refers to a redirect the reader refuses to follow. */
  InvalidRedirect: 'invalidRedirect',
  /** Refers to a page the reader did not recognize. */
  Unrecognized: 'unrecognized',
  /** Refers to a read the source's approval does not allow. */
  NotApproved: 'notApproved',
  /** Refers to a provider that failed the read. */
  ProviderFailed: 'providerFailed',
  /** Refers to a provider quota that ran out. */
  QuotaExhausted: 'quotaExhausted',
  /** Refers to a spending budget that ran out. */
  BudgetExceeded: 'budgetExceeded',
  /** Refers to a capability the host does not offer. */
  CapabilityUnavailable: 'capabilityUnavailable',
  /** Refers to a page behind a login. */
  LoginRequired: 'loginRequired',
  /** Refers to an answer that could not be decoded. */
  DecodeError: 'decodeError',
} as const;

export type FetchOutcome = (typeof FetchOutcome)[keyof typeof FetchOutcome];

/** Defines why a run stopped, mirroring the backend `RunReason`. */
export const RunReason = {
  /** Refers to a source read to its end. */
  Exhausted: 'exhausted',
  /** Refers to a read that found no items. */
  NoItems: 'noItems',
  /** Refers to the page limit. */
  PageLimit: 'pageLimit',
  /** Refers to the item limit. */
  ItemLimit: 'itemLimit',
  /** Refers to the request limit. */
  RequestLimit: 'requestLimit',
  /** Refers to the byte limit. */
  ByteLimit: 'byteLimit',
  /** Refers to the time limit. */
  TimeLimit: 'timeLimit',
  /** Refers to a page the read saw twice. */
  RepeatedPage: 'repeatedPage',
  /** Refers to a page of items the read already had. */
  RepeatedItems: 'repeatedItems',
  /** Refers to too many failed detail reads. */
  DetailFailures: 'detailFailures',
  /** Refers to the hard spending budget. */
  BudgetHard: 'budgetHard',
  /** Refers to a provider quota that ran out. */
  QuotaExhausted: 'quotaExhausted',
  /** Refers to a time window that closed. */
  WindowClosed: 'windowClosed',
  /** Refers to a run an operator cancelled. */
  Cancelled: 'cancelled',
  /** Refers to a run cut off before it finished. */
  Interrupted: 'interrupted',
  /** Refers to a run whose lease expired. */
  LeaseExpired: 'leaseExpired',
  /** Refers to a run that failed to execute. */
  ExecutionFailed: 'executionFailed',
  /** Refers to a stop that the source's fetch outcome explains. */
  SourceOutcome: 'sourceOutcome',
} as const;

export type RunReason = (typeof RunReason)[keyof typeof RunReason];

/** Defines where a subscription stands. */
export const SubscriptionState = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the suspended state. */
  Suspended: 'suspended',
  /** Refers to the archived state. */
  Archived: 'archived',
} as const;

export type SubscriptionState = (typeof SubscriptionState)[keyof typeof SubscriptionState];

/** Defines the flags a capture leaves on a post. */
export const CaptureFlag = {
  /** Refers to the flag for photos the capture did not extract. */
  PhotosNotExtracted: 'source_warning:photos_not_extracted',
  /** Refers to the flag for a gallery the capture did not finish. */
  PhotosIncomplete: 'source_warning:photos_incomplete',
  /** Refers to the flag for a phone number that needs a manual reveal. */
  PhoneRevealRequired: 'source_warning:phone_reveal_required',
  /** Refers to the flag for a photo that could not be copied. */
  PhotoCopyFailed: 'photo_copy_failed',
} as const;

export type CaptureFlag = (typeof CaptureFlag)[keyof typeof CaptureFlag];

/** Defines what a listing's build year states. */
export const BuildYearRole = {
  /** Refers to the year the building was built or handed over. */
  BuiltOrHandover: 'builtOrHandover',
  /** Refers to the year the building is handed over. */
  Handover: 'handover',
  /** Refers to the year the building was built. */
  Built: 'built',
} as const;

export type BuildYearRole = (typeof BuildYearRole)[keyof typeof BuildYearRole];

/** Defines how a model call ended. */
export const CallOutcome = {
  /** Refers to the succeeded outcome. */
  Succeeded: 'succeeded',
  /** Refers to the failed outcome. */
  Failed: 'failed',
  /** Refers to the refused outcome. */
  Refused: 'refused',
  /** Refers to the schema-invalid outcome. */
  SchemaInvalid: 'schemaInvalid',
} as const;

export type CallOutcome = (typeof CallOutcome)[keyof typeof CallOutcome];

/** Defines what kind of error ended a model call, as the AI contract's `AiErrorKind` names it. */
export const CallErrorKind = {
  /** Refers to an error of no known kind. */
  Unknown: 'unknown',
  /** Refers to a connection that failed. */
  Network: 'network',
  /** Refers to a call that timed out. */
  Timeout: 'timeout',
  /** Refers to a call the provider throttled. */
  RateLimited: 'rateLimited',
  /** Refers to a credential the provider rejected. */
  Unauthorized: 'unauthorized',
  /** Refers to a provider that was unavailable. */
  Unavailable: 'unavailable',
  /** Refers to a request the provider rejected. */
  BadRequest: 'badRequest',
  /** Refers to content the provider's filter stopped. */
  ContentFiltered: 'contentFiltered',
  /** Refers to a response that could not be read. */
  InvalidResponse: 'invalidResponse',
  /** Refers to an answer that broke the output schema. */
  SchemaMismatch: 'schemaMismatch',
  /** Refers to a provider that is not configured. */
  NotConfigured: 'notConfigured',
} as const;

export type CallErrorKind = (typeof CallErrorKind)[keyof typeof CallErrorKind];

/** Defines how two posts' content matches. */
export const PostDuplicateMatch = {
  /** Refers to content that matches exactly. */
  Exact: 'exact',
  /** Refers to content that is close. */
  Similar: 'similar',
} as const;

export type PostDuplicateMatch = (typeof PostDuplicateMatch)[keyof typeof PostDuplicateMatch];

/** Defines what a link check saw, as the be contract's `LinkSignal` names it. */
export const LinkCheckOutcome = {
  /** Refers to a link that was seen. */
  Present: 'Present',
  /** Refers to a weak sign the link is gone. */
  WeakNegative: 'WeakNegative',
  /** Refers to a strong sign the link is gone. */
  StrongNegative: 'StrongNegative',
} as const;

export type LinkCheckOutcome = (typeof LinkCheckOutcome)[keyof typeof LinkCheckOutcome];

/** Defines the kind of run that checked a link, in the stored snake_case names of `WorkKind`. */
export const LinkCheckRunKind = {
  /** Refers to a capture run. */
  Capture: 'capture',
  /** Refers to a post_preview_capture run. */
  PostPreviewCapture: 'post_preview_capture',
  /** Refers to a refresh run. */
  Refresh: 'refresh',
  /** Refers to a sweep run. */
  Sweep: 'sweep',
  /** Refers to a check run. */
  Check: 'check',
  /** Refers to a metrics run. */
  Metrics: 'metrics',
  /** Refers to a link run. */
  Link: 'link',
  /** Refers to a intake run. */
  Intake: 'intake',
  /** Refers to a post_follow_up_capture run. */
  PostFollowUpCapture: 'post_follow_up_capture',
  /** Refers to a post_content_processing run. */
  PostContentProcessing: 'post_content_processing',
} as const;

export type LinkCheckRunKind = (typeof LinkCheckRunKind)[keyof typeof LinkCheckRunKind];

/** Defines the challenge a host last raised, as the Sources contract's `ChallengeKind` names it. */
export const HostChallengeKind = {
  /** Refers to a script interstitial. */
  JsInterstitial: 'JsInterstitial',
  /** Refers to a reCAPTCHA. */
  CaptchaRecaptcha: 'CaptchaRecaptcha',
  /** Refers to an hCaptcha. */
  CaptchaHcaptcha: 'CaptchaHcaptcha',
  /** Refers to a Turnstile check. */
  CaptchaTurnstile: 'CaptchaTurnstile',
  /** Refers to a GeeTest check. */
  CaptchaGeetest: 'CaptchaGeetest',
  /** Refers to a Friendly Captcha check. */
  CaptchaFriction: 'CaptchaFriction',
  /** Refers to another captcha. */
  CaptchaOther: 'CaptchaOther',
  /** Refers to a waiting room. */
  WaitingRoom: 'WaitingRoom',
  /** Refers to a login wall. */
  LoginWall: 'LoginWall',
} as const;

export type HostChallengeKind = (typeof HostChallengeKind)[keyof typeof HostChallengeKind];

/** Defines where a post link stands at its source. */
export const LinkState = {
  /** Refers to the live state. */
  Live: 'live',
  /** Refers to the suspect state. */
  Suspect: 'suspect',
  /** Refers to the gone state. */
  Gone: 'gone',
  /** Refers to the relisted state. */
  Relisted: 'relisted',
} as const;

export type LinkState = (typeof LinkState)[keyof typeof LinkState];

/** Defines what a post is, as the be contract's `PostKind` names it. */
export const PostKind = {
  /** Refers to the event kind. */
  Event: 'event',
  /** Refers to the listing kind. */
  Listing: 'listing',
  /** Refers to the offer kind. */
  Offer: 'offer',
  /** Refers to the news kind. */
  News: 'news',
  /** Refers to the promo kind. */
  Promo: 'promo',
  /** Refers to the discussion kind. */
  Discussion: 'discussion',
  /** Refers to the other kind. */
  Other: 'other',
} as const;

export type PostKind = (typeof PostKind)[keyof typeof PostKind];

/** Defines what a post price is. */
export const PriceRole = {
  /** Refers to the listed role. */
  Listed: 'listed',
  /** Refers to the ticket role. */
  Ticket: 'ticket',
  /** Refers to the mentioned role. */
  Mentioned: 'mentioned',
} as const;

export type PriceRole = (typeof PriceRole)[keyof typeof PriceRole];

/** Defines what a post date is. */
export const DateRole = {
  /** Refers to the start role. */
  Start: 'start',
  /** Refers to the end role. */
  End: 'end',
  /** Refers to the deadline role. */
  Deadline: 'deadline',
  /** Refers to the posted role. */
  Posted: 'posted',
  /** Refers to the mentioned role. */
  Mentioned: 'mentioned',
} as const;

export type DateRole = (typeof DateRole)[keyof typeof DateRole];

/** Defines the kind of a post contact. */
export const ContactKind = {
  /** Refers to the phone kind. */
  Phone: 'phone',
  /** Refers to the handle kind. */
  Handle: 'handle',
  /** Refers to the email kind. */
  Email: 'email',
  /** Refers to the url kind. */
  Url: 'url',
} as const;

export type ContactKind = (typeof ContactKind)[keyof typeof ContactKind];

/** Defines the kind of a post link. */
export const PostLinkKind = {
  /** Refers to the ticket kind. */
  Ticket: 'ticket',
  /** Refers to the social kind. */
  Social: 'social',
  /** Refers to the messenger kind. */
  Messenger: 'messenger',
  /** Refers to the map kind. */
  Map: 'map',
  /** Refers to the site kind. */
  Site: 'site',
  /** Refers to the other kind. */
  Other: 'other',
} as const;

export type PostLinkKind = (typeof PostLinkKind)[keyof typeof PostLinkKind];

/** Defines the type of a subscription event, mirroring `DeliveryEventType`. */
export const DeliveryEventType = {
  /** Refers to a post the subscription sees for the first time. */
  PostNew: 'post.new',
  /** Refers to a new revision of a held post. */
  PostChanged: 'post.changed',
  /** Refers to an extraction that finished after delivery. */
  PostExtracted: 'post.extracted',
  /** Refers to a link moving between live, suspect, gone and relisted. */
  LinkState: 'link.state',
  /** Refers to a finished run. */
  PipelineRun: 'pipeline.run',
  /** Refers to a pipeline health change. */
  PipelineHealth: 'pipeline.health',
  /** Refers to a merge. */
  PostMerged: 'post.merged',
  /** Refers to an undone merge. */
  PostUnmerged: 'post.unmerged',
  /** Refers to a purged post. */
  PostPurged: 'post.purged',
  /** Refers to a post that came back after it was gone. */
  PostRelisted: 'post.relisted',
  /** Refers to a held post whose newest revision no longer passes the filter. */
  PostUnmatched: 'post.unmatched',
} as const;

export type DeliveryEventType = (typeof DeliveryEventType)[keyof typeof DeliveryEventType];

/** Defines the type of a subject change feed event, mirroring `SubjectEventType`. */
export const SubjectEventType = {
  /** Refers to a new subject. */
  SubjectCreated: 'subject.created',
  /** Refers to a change to the subject itself. */
  SubjectChanged: 'subject.changed',
  /** Refers to a subject folded into another. */
  SubjectMerged: 'subject.merged',
  /** Refers to two subjects kept apart. */
  SubjectSplit: 'subject.split',
  /** Refers to a new real occurrence. */
  OccurrenceAdded: 'occurrence.added',
  /** Refers to a real occurrence that changed. */
  OccurrenceChanged: 'occurrence.changed',
  /** Refers to a predicted occurrence a source confirmed. */
  OccurrenceConfirmed: 'occurrence.confirmed',
  /** Refers to a predicted next occurrence. */
  OccurrencePredicted: 'occurrence.predicted',
  /** Refers to a predicted occurrence withdrawn. */
  OccurrenceRemoved: 'occurrence.removed',
} as const;

export type SubjectEventType = (typeof SubjectEventType)[keyof typeof SubjectEventType];

/** Defines the kind of extraction step that produced a value. */
export const ExtractionTier = {
  /** Refers to a value read directly from the source. */
  Deterministic: 'deterministic',
  /** Refers to a value derived by rules. */
  Rules: 'rules',
  /** Refers to a value matched by embeddings. */
  Embeddings: 'embeddings',
  /** Refers to a value from a small model. */
  SmallModel: 'smallModel',
  /** Refers to a value from a large model. */
  LargeModel: 'largeModel',
} as const;

export type ExtractionTier = (typeof ExtractionTier)[keyof typeof ExtractionTier];

/** Defines one fact a post changes about its subject. */
export const SubjectPostChange = {
  /** Refers to a change of dates. */
  Dates: 'dates',
  /** Refers to a change of place. */
  Place: 'place',
  /** Refers to a change of price. */
  Price: 'price',
  /** Refers to a change of program. */
  Program: 'program',
  /** Refers to a change of registration. */
  Registration: 'registration',
  /** Refers to a change of deadline. */
  Deadline: 'deadline',
  /** Refers to a change of results. */
  Results: 'results',
  /** Refers to a change of status. */
  Status: 'status',
  /** Refers to a change of unsure. */
  Unsure: 'unsure',
} as const;

export type SubjectPostChange = (typeof SubjectPostChange)[keyof typeof SubjectPostChange];

/** Defines one part a feed event changes. */
export const SubjectEventChange = {
  /** Refers to a change of dates. */
  Dates: 'dates',
  /** Refers to a change of status. */
  Status: 'status',
  /** Refers to a change of place. */
  Place: 'place',
  /** Refers to a change of cadence. */
  Cadence: 'cadence',
  /** Refers to a change of price. */
  Price: 'price',
} as const;

export type SubjectEventChange = (typeof SubjectEventChange)[keyof typeof SubjectEventChange];

/** Defines how a listed property changes hands. */
export const ListingTransaction = {
  /** Refers to the rent transaction. */
  Rent: 'rent',
  /** Refers to the sale transaction. */
  Sale: 'sale',
  /** Refers to the exchange transaction. */
  Exchange: 'exchange',
  /** Refers to the other transaction. */
  Other: 'other',
} as const;

export type ListingTransaction = (typeof ListingTransaction)[keyof typeof ListingTransaction];

/** Defines the period a listing price covers. */
export const ListingPeriod = {
  /** Refers to the hour period. */
  Hour: 'hour',
  /** Refers to the night period. */
  Night: 'night',
  /** Refers to the day period. */
  Day: 'day',
  /** Refers to the week period. */
  Week: 'week',
  /** Refers to the month period. */
  Month: 'month',
  /** Refers to the year period. */
  Year: 'year',
} as const;

export type ListingPeriod = (typeof ListingPeriod)[keyof typeof ListingPeriod];

/** Defines how an attempt of a run step ended, mirroring `RunAttemptOutcome`: snake_case on the wire. */
export const RunAttemptOutcome = {
  /** Refers to the ok outcome. */
  Ok: 'ok',
  /** Refers to the gone outcome. */
  Gone: 'gone',
  /** Refers to the robots disallowed outcome. */
  RobotsDisallowed: 'robots_disallowed',
  /** Refers to the restricted outcome. */
  Restricted: 'restricted',
  /** Refers to the challenge outcome. */
  Challenge: 'challenge',
  /** Refers to the waiting room outcome. */
  WaitingRoom: 'waiting_room',
  /** Refers to the blocked outcome. */
  Blocked: 'blocked',
  /** Refers to the rate limited outcome. */
  RateLimited: 'rate_limited',
  /** Refers to the render required outcome. */
  RenderRequired: 'render_required',
  /** Refers to the network error outcome. */
  NetworkError: 'network_error',
  /** Refers to the fetch timeout outcome. */
  FetchTimeout: 'fetch_timeout',
  /** Refers to the http error outcome. */
  HttpError: 'http_error',
  /** Refers to the unexpected content outcome. */
  UnexpectedContent: 'unexpected_content',
  /** Refers to the response too large outcome. */
  ResponseTooLarge: 'response_too_large',
  /** Refers to the invalid redirect outcome. */
  InvalidRedirect: 'invalid_redirect',
  /** Refers to the unrecognized outcome. */
  Unrecognized: 'unrecognized',
  /** Refers to the not approved outcome. */
  NotApproved: 'not_approved',
  /** Refers to the provider failed outcome. */
  ProviderFailed: 'provider_failed',
  /** Refers to the quota exhausted outcome. */
  QuotaExhausted: 'quota_exhausted',
  /** Refers to the budget exceeded outcome. */
  BudgetExceeded: 'budget_exceeded',
  /** Refers to the capability unavailable outcome. */
  CapabilityUnavailable: 'capability_unavailable',
  /** Refers to the login required outcome. */
  LoginRequired: 'login_required',
  /** Refers to the decode error outcome. */
  DecodeError: 'decode_error',
  /** Refers to the interrupted outcome. */
  Interrupted: 'interrupted',
  /** Refers to the cancelled outcome. */
  Cancelled: 'cancelled',
} as const;

export type RunAttemptOutcome = (typeof RunAttemptOutcome)[keyof typeof RunAttemptOutcome];

/** Defines what a tenant's API key may do, mirroring `ApiKeyScope`. */
export const ApiKeyScope = {
  /** Refers to the pipelines:read scope. */
  PipelinesRead: 'pipelines:read',
  /** Refers to the pipelines:run scope. */
  PipelinesRun: 'pipelines:run',
  /** Refers to the pipelines:manage scope. */
  PipelinesManage: 'pipelines:manage',
  /** Refers to the subscriptions:manage scope. */
  SubscriptionsManage: 'subscriptions:manage',
  /** Refers to the events:read scope. */
  EventsRead: 'events:read',
  /** Refers to the links:submit scope. */
  LinksSubmit: 'links:submit',
  /** Refers to the entries:write scope. */
  EntriesWrite: 'entries:write',
  /** Refers to the posts:read scope. */
  PostsRead: 'posts:read',
} as const;

export type ApiKeyScope = (typeof ApiKeyScope)[keyof typeof ApiKeyScope];
