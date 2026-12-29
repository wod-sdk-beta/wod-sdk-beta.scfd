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
export const ExtractionUseCaseType = {
  /** Refers to the extract-event case. */
  ExtractEvent: 'extract-event',
  /** Refers to the extract-listing case. */
  ExtractListing: 'extract-listing',
} as const;

export type ExtractionUseCaseType = (typeof ExtractionUseCaseType)[keyof typeof ExtractionUseCaseType];

/** Defines the model pass over a post. */
export const ProcessingPassType = {
  /** Refers to the tagging pass. */
  PostTags: 'post-tags',
  /** Refers to the event extraction. */
  ExtractEvent: 'extract-event',
  /** Refers to the listing extraction. */
  ExtractListing: 'extract-listing',
} as const;

export type ProcessingPassType = (typeof ProcessingPassType)[keyof typeof ProcessingPassType];

/** Defines when a post's subject happens relative to its publication. */
export const PostTimeframeType = {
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

export type PostTimeframeType = (typeof PostTimeframeType)[keyof typeof PostTimeframeType];

/** Defines why a model pass has no answer. */
export const AiFailureReasonType = {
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

export type AiFailureReasonType = (typeof AiFailureReasonType)[keyof typeof AiFailureReasonType];

/** Defines whether a post states a rental term. */
export const RentalTermStatus = {
  /** Refers to a term the post does not have. */
  Absent: 'absent',
  /** Refers to a term the post states. */
  Present: 'present',
  /** Refers to a term the post states in conflicting ways. */
  Conflict: 'conflict',
} as const;

export type RentalTermStatus = (typeof RentalTermStatus)[keyof typeof RentalTermStatus];

/** Defines how exactly a date is known. */
export const DatePrecisionLevel = {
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

export type DatePrecisionLevel = (typeof DatePrecisionLevel)[keyof typeof DatePrecisionLevel];

/** Defines whether a date is stated by the post or estimated, as the be contract's `DateCertaintyType` names it. */
export const DateCertaintyType = {
  /** Refers to a date the post states. */
  Stated: 'stated',
  /** Refers to a date estimated from the post. */
  Estimated: 'estimated',
} as const;

export type DateCertaintyType = (typeof DateCertaintyType)[keyof typeof DateCertaintyType];

/** Defines how often an event runs, as the be subject module's `SubjectConstants.Cadences` names it. */
export const CadenceType = {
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

export type CadenceType = (typeof CadenceType)[keyof typeof CadenceType];

/** Defines what a listing offers. */
export const ListingOfferType = {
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
  /** Refers to an offer the model could not tell. */
  Unsure: 'unsure',
} as const;

export type ListingOfferType = (typeof ListingOfferType)[keyof typeof ListingOfferType];

/** Defines what kind of property a listing offers. */
export const ListingPropertyType = {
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

export type ListingPropertyType = (typeof ListingPropertyType)[keyof typeof ListingPropertyType];

/** Defines what a listing price is counted per. */
export const ListingPriceBasisType = {
  /** Refers to the per-square-meter basis. */
  PerSquareMeter: 'per-square-meter',
} as const;

export type ListingPriceBasisType = (typeof ListingPriceBasisType)[keyof typeof ListingPriceBasisType];

/** Defines what a listed space is used for. */
export const ListingSpaceUseType = {
  /** Refers to the residential use. */
  Residential: 'residential',
  /** Refers to the commercial use. */
  Commercial: 'commercial',
  /** Refers to the mixed use. */
  Mixed: 'mixed',
} as const;

export type ListingSpaceUseType = (typeof ListingSpaceUseType)[keyof typeof ListingSpaceUseType];

/** Defines the kind of a commercial space. */
export const ListingCommercialType = {
  /** Refers to the office kind. */
  Office: 'office',
  /** Refers to the retail kind. */
  Retail: 'retail',
  /** Refers to the warehouse kind. */
  Warehouse: 'warehouse',
  /** Refers to the industrial kind. */
  Industrial: 'industrial',
  /** Refers to the food-service kind. */
  FoodService: 'food-service',
} as const;

export type ListingCommercialType = (typeof ListingCommercialType)[keyof typeof ListingCommercialType];

/** Defines how an event is entered. */
export const EventAccessType = {
  /** Refers to the free kind. */
  Free: 'free',
  /** Refers to the ticketed kind. */
  Ticketed: 'ticketed',
  /** Refers to entry by application. */
  Application: 'application',
  /** Refers to the unknown kind. */
  Unknown: 'unknown',
} as const;

export type EventAccessType = (typeof EventAccessType)[keyof typeof EventAccessType];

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
export const LinkRoleType = {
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

export type LinkRoleType = (typeof LinkRoleType)[keyof typeof LinkRoleType];

/** Defines the kind of a post media item. */
export const MediaType = {
  /** Refers to the image kind. */
  Image: 'image',
  /** Refers to the video kind. */
  Video: 'video',
  /** Refers to the document kind. */
  Document: 'document',
  /** Refers to the thumbnail kind. */
  Thumbnail: 'thumbnail',
} as const;

export type MediaType = (typeof MediaType)[keyof typeof MediaType];

/** Defines the kind of a location mention. */
export const LocationType = {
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

export type LocationType = (typeof LocationType)[keyof typeof LocationType];

/** Defines what a subscription follows, mirroring the backend `SubscriptionType`. */
export const SubscriptionType = {
  /** Refers to one pipeline's posts. */
  Channel: 'channel',
  /** Refers to every post with one of its tags. */
  Tag: 'tag',
  /** Refers to every post with one of its keyword sets. */
  Keyword: 'keyword',
  /** Refers to every post its named selector matches. */
  Selector: 'selector',
} as const;

export type SubscriptionType = (typeof SubscriptionType)[keyof typeof SubscriptionType];

/** Defines what a new subscription gets of the posts written before it. */
export const BackfillModeType = {
  /** Refers to every post the source still holds. */
  Live: 'live',
  /** Refers to new events only. */
  None: 'none',
  /** Refers to the posts last updated since a given time. */
  Since: 'since',
} as const;

export type BackfillModeType = (typeof BackfillModeType)[keyof typeof BackfillModeType];

/** Defines a selector's verdict on a post. */
export const SelectorVerdictType = {
  /** Refers to a post the selector matches. */
  Match: 'match',
  /** Refers to a post the selector does not match. */
  NoMatch: 'noMatch',
  /** Refers to a post the selector cannot judge yet. */
  Pending: 'pending',
} as const;

export type SelectorVerdictType = (typeof SelectorVerdictType)[keyof typeof SelectorVerdictType];

/** Defines how a subscription gets its posts. */
export const DeliveryModeType = {
  /** Refers to the pull mode. */
  Pull: 'pull',
  /** Refers to the webhook mode. */
  Webhook: 'webhook',
  /** Refers to the mode that pushes and keeps a pull cursor. */
  Both: 'both',
} as const;

export type DeliveryModeType = (typeof DeliveryModeType)[keyof typeof DeliveryModeType];

/** Defines how a source read ended, mirroring the backend `FetchOutcomeType`. */
export const FetchOutcomeType = {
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

export type FetchOutcomeType = (typeof FetchOutcomeType)[keyof typeof FetchOutcomeType];

/** Defines why a run stopped, mirroring the backend `RunReasonType`. */
export const RunReasonType = {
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

export type RunReasonType = (typeof RunReasonType)[keyof typeof RunReasonType];

/** Defines where a subscription stands. */
export const SubscriptionStatus = {
  /** Refers to the active state. */
  Active: 'active',
  /** Refers to the suspended state. */
  Suspended: 'suspended',
  /** Refers to the archived state. */
  Archived: 'archived',
} as const;

export type SubscriptionStatus = (typeof SubscriptionStatus)[keyof typeof SubscriptionStatus];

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
export const ListingBuildYearRoleType = {
  /** Refers to the year the building was built or handed over. */
  BuiltOrHandover: 'builtOrHandover',
  /** Refers to the year the building is handed over. */
  Handover: 'handover',
  /** Refers to the year the building was built. */
  Built: 'built',
} as const;

export type ListingBuildYearRoleType = (typeof ListingBuildYearRoleType)[keyof typeof ListingBuildYearRoleType];

/** Defines how a model call ended. */
export const AiOutcome = {
  /** Refers to the succeeded outcome. */
  Succeeded: 'succeeded',
  /** Refers to the failed outcome. */
  Failed: 'failed',
  /** Refers to the refused outcome. */
  Refused: 'refused',
  /** Refers to the schema-invalid outcome. */
  SchemaInvalid: 'schemaInvalid',
} as const;

export type AiOutcome = (typeof AiOutcome)[keyof typeof AiOutcome];

/** Defines what kind of error ended a model call, as the AI contract's `AiErrorKind` names it. */
export const AiErrorKind = {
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

export type AiErrorKind = (typeof AiErrorKind)[keyof typeof AiErrorKind];

/** Defines how two posts' content matches. */
export const PostDuplicateMatchType = {
  /** Refers to content that matches exactly. */
  Exact: 'exact',
  /** Refers to content that is close. */
  Similar: 'similar',
} as const;

export type PostDuplicateMatchType = (typeof PostDuplicateMatchType)[keyof typeof PostDuplicateMatchType];

/** Defines what a link check saw, as the be contract's `LinkSignalType` names it. */
export const LinkSignalType = {
  /** Refers to a link that was seen. */
  Present: 'Present',
  /** Refers to a weak sign the link is gone. */
  WeakNegative: 'WeakNegative',
  /** Refers to a strong sign the link is gone. */
  StrongNegative: 'StrongNegative',
} as const;

export type LinkSignalType = (typeof LinkSignalType)[keyof typeof LinkSignalType];

/** Defines the kind of run that checked a link, in the stored snake_case names of `WorkType`. */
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

/** Defines what holds a host lane's work back, mirroring the backend `HostPauseScopeType`. */
export const HostPauseScopeType = {
  /** Refers to the pause or Retry-After of the whole host. */
  Host: 'host',
  /** Refers to the pause of the one lane. */
  Lane: 'lane',
} as const;

export type HostPauseScopeType = (typeof HostPauseScopeType)[keyof typeof HostPauseScopeType];

/** Defines the challenge a host last raised, as the Sources contract's `ChallengeType` names it. */
export const ChallengeType = {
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
  /** Refers to a page blocked for this country or region. */
  GeoBlock: 'GeoBlock',
  /** Refers to a legal restriction (451) that names no region. */
  LegalRestriction: 'LegalRestriction',
} as const;

export type ChallengeType = (typeof ChallengeType)[keyof typeof ChallengeType];

/** Defines where a post link stands at its source. */
export const LinkStatus = {
  /** Refers to the live state. */
  Live: 'live',
  /** Refers to the suspect state. */
  Suspect: 'suspect',
  /** Refers to the gone state. */
  Gone: 'gone',
  /** Refers to the relisted state. */
  Relisted: 'relisted',
} as const;

export type LinkStatus = (typeof LinkStatus)[keyof typeof LinkStatus];

/** Defines what a post is, as the be contract's `PostType` names it. */
export const PostType = {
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

export type PostType = (typeof PostType)[keyof typeof PostType];

/** Defines what a post price is. */
export const PriceRoleType = {
  /** Refers to the listed role. */
  Listed: 'listed',
  /** Refers to the ticket role. */
  Ticket: 'ticket',
  /** Refers to the mentioned role. */
  Mentioned: 'mentioned',
} as const;

export type PriceRoleType = (typeof PriceRoleType)[keyof typeof PriceRoleType];

/** Defines what a post date is. */
export const DateRoleType = {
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

export type DateRoleType = (typeof DateRoleType)[keyof typeof DateRoleType];

/** Defines the kind of a post contact. */
export const ContactType = {
  /** Refers to the phone kind. */
  Phone: 'phone',
  /** Refers to the handle kind. */
  Handle: 'handle',
  /** Refers to the email kind. */
  Email: 'email',
  /** Refers to the url kind. */
  Url: 'url',
} as const;

export type ContactType = (typeof ContactType)[keyof typeof ContactType];

/** Defines the kind of a post link. */
export const PostLinkType = {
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

export type PostLinkType = (typeof PostLinkType)[keyof typeof PostLinkType];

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
  /** Refers to an update to the subject itself. */
  SubjectUpdated: 'subject.updated',
  /** Refers to a subject folded into another. */
  SubjectMerged: 'subject.merged',
  /** Refers to two subjects kept apart. */
  SubjectSplit: 'subject.split',
  /** Refers to a new real occurrence. */
  OccurrenceAdded: 'occurrence.added',
  /** Refers to a real occurrence that was updated. */
  OccurrenceUpdated: 'occurrence.updated',
  /** Refers to a predicted occurrence a source confirmed. */
  OccurrenceConfirmed: 'occurrence.confirmed',
  /** Refers to a predicted next occurrence. */
  OccurrencePredicted: 'occurrence.predicted',
  /** Refers to a predicted occurrence withdrawn. */
  OccurrenceRemoved: 'occurrence.removed',
} as const;

export type SubjectEventType = (typeof SubjectEventType)[keyof typeof SubjectEventType];

/** Defines the kind of extraction step that produced a value. */
export const ExtractionTierLevel = {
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

export type ExtractionTierLevel = (typeof ExtractionTierLevel)[keyof typeof ExtractionTierLevel];

/** Defines one fact a post updates about its subject. */
export const SubjectPostUpdateType = {
  /** Refers to an update of dates. */
  Dates: 'dates',
  /** Refers to an update of place. */
  Place: 'place',
  /** Refers to an update of price. */
  Price: 'price',
  /** Refers to an update of program. */
  Program: 'program',
  /** Refers to an update of registration. */
  Registration: 'registration',
  /** Refers to an update of deadline. */
  Deadline: 'deadline',
  /** Refers to an update of results. */
  Results: 'results',
  /** Refers to an update of status. */
  Status: 'status',
  /** Refers to an update of unsure. */
  Unsure: 'unsure',
} as const;

export type SubjectPostUpdateType = (typeof SubjectPostUpdateType)[keyof typeof SubjectPostUpdateType];

/** Defines one part a feed event updates. */
export const SubjectEventUpdateType = {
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

export type SubjectEventUpdateType = (typeof SubjectEventUpdateType)[keyof typeof SubjectEventUpdateType];

/** Defines how a listed property changes hands. */
export const ListingTransactionType = {
  /** Refers to the rent transaction. */
  Rent: 'rent',
  /** Refers to the sale transaction. */
  Sale: 'sale',
  /** Refers to the exchange transaction. */
  Exchange: 'exchange',
  /** Refers to the other transaction. */
  Other: 'other',
} as const;

export type ListingTransactionType = (typeof ListingTransactionType)[keyof typeof ListingTransactionType];

/** Defines the period a listing price covers. */
export const ListingPeriodType = {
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

export type ListingPeriodType = (typeof ListingPeriodType)[keyof typeof ListingPeriodType];

/** Defines how an attempt of a run step ended, mirroring `RunAttemptOutcomeType`. */
export const RunAttemptOutcomeType = {
  /** Refers to the ok outcome. */
  Ok: 'ok',
  /** Refers to the gone outcome. */
  Gone: 'gone',
  /** Refers to the robots disallowed outcome. */
  RobotsDisallowed: 'robotsDisallowed',
  /** Refers to the restricted outcome. */
  Restricted: 'restricted',
  /** Refers to the challenge outcome. */
  Challenge: 'challenge',
  /** Refers to the waiting room outcome. */
  WaitingRoom: 'waitingRoom',
  /** Refers to the blocked outcome. */
  Blocked: 'blocked',
  /** Refers to the rate limited outcome. */
  RateLimited: 'rateLimited',
  /** Refers to the render required outcome. */
  RenderRequired: 'renderRequired',
  /** Refers to the network error outcome. */
  NetworkError: 'networkError',
  /** Refers to the fetch timeout outcome. */
  FetchTimeout: 'fetchTimeout',
  /** Refers to the http error outcome. */
  HttpError: 'httpError',
  /** Refers to the unexpected content outcome. */
  UnexpectedContent: 'unexpectedContent',
  /** Refers to the response too large outcome. */
  ResponseTooLarge: 'responseTooLarge',
  /** Refers to the invalid redirect outcome. */
  InvalidRedirect: 'invalidRedirect',
  /** Refers to the unrecognized outcome. */
  Unrecognized: 'unrecognized',
  /** Refers to the not approved outcome. */
  NotApproved: 'notApproved',
  /** Refers to the provider failed outcome. */
  ProviderFailed: 'providerFailed',
  /** Refers to the quota exhausted outcome. */
  QuotaExhausted: 'quotaExhausted',
  /** Refers to the budget exceeded outcome. */
  BudgetExceeded: 'budgetExceeded',
  /** Refers to the capability unavailable outcome. */
  CapabilityUnavailable: 'capabilityUnavailable',
  /** Refers to the login required outcome. */
  LoginRequired: 'loginRequired',
  /** Refers to the decode error outcome. */
  DecodeError: 'decodeError',
  /** Refers to the interrupted outcome. */
  Interrupted: 'interrupted',
  /** Refers to the cancelled outcome. */
  Cancelled: 'cancelled',
} as const;

export type RunAttemptOutcomeType = (typeof RunAttemptOutcomeType)[keyof typeof RunAttemptOutcomeType];
