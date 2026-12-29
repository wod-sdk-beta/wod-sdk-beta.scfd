import { countEnglish } from '../../../../to-extract/foundation/i18n/PluralForms';

/** Contains the English words of the subscribers page and of what its actions say. */
export const EnglishSubscribers = {
  title: 'Subscribers',
  description: 'The products that receive posts.',
  all: 'All subscribers',
  /** Subjects of a failed read. */
  read: {
    subscribers: 'The subscribers',
    subscriptions: 'The subscriptions',
    section: 'The section',
    sections: 'The sections',
  },
  sectionUnavailable: 'This section is unavailable in the open workspace.',
  loading: 'Loading subscribers…',
  none: 'No subscribers yet.',
  noneInSection: 'No subscribers follow this section.',
  since: (date: string) => `since ${date}`,
  statuses: { active: 'active', suspended: 'suspended' },
  register: 'Register a subscriber',
  registerButton: 'Register subscriber',
  newName: 'New subscriber name',
  nameExample: 'events',
  nameNeedsLatin: 'Use a name with Latin letters or digits.',
  registered: 'Subscriber registered.',
  /** A subscriber whose name is not loaded. */
  unnamed: 'Subscriber',
  subscriptions: {
    title: 'Subscriptions',
    description: 'Which source and section, or which tag or keyword, each subscriber follows.',
    loading: 'Loading subscriptions…',
    none: 'No subscriptions in this workspace.',
    noneInSection: 'No active subscriptions to this section.',
    statuses: { active: 'active', suspended: 'suspended', archived: 'archived' },
    modes: { pull: 'pulls its posts', webhook: 'webhook', both: 'both' },
    selector: (name: string) => `Selector · ${name}`,
    selection: 'A selection of posts',
    tags: (tags: string) => `Tag · ${tags}`,
    keywords: (keywords: string) => `Keyword · ${keywords}`,
    /** When the subscriber last pulled its posts. */
    readAt: (ago: string) => `read ${ago}`,
    neverRead: 'never read',
    noneWaiting: 'nothing waiting',
    /** Deliveries the subscriber has not pulled yet; more than were counted read as `at least`. */
    waiting: (count: number, hasMore: boolean, ago: string) =>
      `${hasMore ? 'at least ' : ''}${countEnglish(count, 'event')} waiting, the oldest came ${ago}`,
    /** The one tag a subscription is narrowed to. */
    onlyTag: (tag: string) => `only tag ${tag}`,
    /** A filter of a kind this console does not know. */
    only: (filter: string) => `only ${filter}`,
    sourceGone: 'A source no longer in this workspace',
    sectionLoading: 'Loading its section…',
    sectionNotLoaded: 'Its section could not be loaded',
    create: 'Subscribe a subscriber',
    createButton: 'Subscribe',
    created: 'Subscription created.',
    subscriber: 'Subscriber',
    source: 'Source',
    section: 'Section',
    choose: 'Choose',
  },
};

/** The shape every language of these texts has. */
export type SubscribersTexts = typeof EnglishSubscribers;
