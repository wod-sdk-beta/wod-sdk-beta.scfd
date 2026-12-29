import { PostType } from '@wod-sdk-beta/fe-scfd/contracts';

/** The types the demo's type filter offers, in the service's order; the service offers every type. */
export const DemoPostTypes = [PostType.Event, PostType.Listing, PostType.Offer, PostType.News, PostType.Other] as const;

/** @internal */
type DemoPostType = (typeof DemoPostTypes)[number];

/** The service's refusals and run sentences the demo answers with, by the message key the service gives them. */
export type DemoServerText =
  | 'PageTokenInvalid'
  | 'content_source_catalog.entry_not_found'
  | 'content_sources.not_found'
  | 'content_sources.package_not_loaded'
  | 'content_sources.unavailable'
  | 'discoveries.cursor_invalid'
  | 'discoveries.status_unknown'
  | 'fetches.deadline_expired'
  | 'pipelines.inactive'
  | 'pipelines.not_found'
  | 'pipelines.schedule_paths_conflict'
  | 'pipelines.stage_disabled'
  | 'request.limit_out_of_range'
  | 'runs.not_found'
  | 'runs.range_invalid'
  | 'schedules.adaptive_interval_too_short'
  | 'schedules.adaptive_range_inverted'
  | 'schedules.cron_fields_missing'
  | 'schedules.cron_with_interval'
  | 'schedules.follow_up_adaptive_interval_too_short'
  | 'schedules.follow_up_batch_out_of_range'
  | 'schedules.follow_up_interval_too_short'
  | 'schedules.gap_out_of_range'
  | 'schedules.interval_too_short'
  | 'schedules.interval_with_cron'
  | 'schedules.model_unused'
  | 'schedules.parallel_out_of_range'
  | 'schedules.processing_batch_out_of_range'
  | 'schedules.processor_unknown'
  | 'schedules.type_repeated'
  | 'steps.unreadable'
  | 'subscriptions.channel_taken'
  | 'subscriptions.cursor_invalid'
  | 'tenants.slug_malformed';

/** The topics the demo's posts and subjects belong to, by their key in the service's taxonomy. */
export type DemoDomain =
  | 'hobbies-interests/arts-and-crafts'
  | 'hobbies-interests/arts-and-crafts/photography'
  | 'real-estate/apartments'
  | 'style-fashion'
  | 'style-fashion/designer-clothing'
  | 'style-fashion/womens-fashion';

/** The labels the service serves with its answers. */
export type DemoServerLabel =
  | 'label.adapter.missing'
  | 'label.adapter.missing_reason'
  | `label.availability.${'gone' | 'live'}`
  | `label.domains.${DemoDomain}`
  | `label.facets.${'availability' | 'language' | 'section' | 'type'}`
  | `label.languages.${'en' | 'ru' | 'uz'}`
  | `label.processors.${'rental-terms@2' | 'saved-reading@1'}`
  | `label.sections.${'concerts' | 'events' | 'exhibitions' | 'fashion' | 'whole_source'}`
  | `label.types.${DemoPostType}`;

/** What only the demo says: its own refusals, and the labels and lines of its made-up sections and publishers. */
export type DemoOwnText =
  | 'demo.never_collects'
  | 'demo.not_found'
  | 'demo.read_fails'
  | 'demo.too_many_requests'
  | `demo.publishers.${
      | 'afisha'
      | 'anons'
      | 'city_philharmonic'
      | 'classified'
      | 'craft_fair'
      | 'domtut'
      | 'kassa_tickets'
      | 'kultura'
      | 'opera_theatre'
      | 'other'
      | 'teplo'
      | 'venue'}`
  | `demo.sections.${'calendar' | 'children' | 'fairs' | 'festivals' | 'rentals' | 'theatre'}`;

export type DemoTextKey = DemoServerText | DemoServerLabel | DemoOwnText;

/** The words of one language; `{Name}` stands for a value, as in the service's own texts. */
export type DemoTexts = Readonly<Record<DemoTextKey, string>>;

/** The values a text names. */
export type DemoParams = Readonly<Record<string, string | number>>;

/** Says a text in the reader's language. */
export type DemoSay = (key: DemoTextKey, params?: DemoParams) => string;

/** A place for a value: `{From}`, or `{Count, plural, one {# день} other {# дня}}`. @internal */
const Placeholder = /\{(\w+)(?:, plural,((?:\s*\w+ \{[^}]*\})+))?\}/g;

/** One form of a counted value. @internal */
const PluralForm = /(\w+) \{([^}]*)\}/g;

/** Only the Russian texts count in forms. @internal */
const PluralRules = new Intl.PluralRules('ru');

/** Reads the texts at every answer, so a switch of the language shows in the next one. */
export function createDemoSay(texts: () => DemoTexts): DemoSay {
  return (key, params = {}) =>
    texts()[key].replace(Placeholder, (place, name: string, forms?: string) => {
      const value = params[name];
      if (value === undefined) return place;
      if (!forms) return String(value);
      const byForm = new Map([...forms.matchAll(PluralForm)].map(([, form, text]) => [form, text!]));
      return (byForm.get(PluralRules.select(Number(value))) ?? byForm.get('other') ?? '#').replace('#', String(value));
    });
}
