/** Contains the English words of the access page. */
export const EnglishAccess = {
  title: 'This session',
  operator: 'You operate SCFD: the shared pool is yours to change.',
  subscriber: 'You belong to a subscriber: operators run and change collections; your permissions cover the rest.',
  unknown: 'This console does not know your permissions, so the server decides on every action.',
  can: 'You can',
  allowed: 'Allowed',
  nothing: 'Nothing yet.',
  cannot: 'You cannot',
  denied: 'Not allowed',
  /** Each permission in the words an operator reads, by its scope. */
  permissions: {
    'pipelines:read': 'See sources, their sections and collections',
    'pipelines:run': 'Start and cancel collections',
    'pipelines:manage': 'Change which sections are collected and how often',
    'posts:read': 'Read collected posts',
    'sources:manage': 'Name sources and file them under publishers',
    'subscriptions:manage': 'Subscribe a subscriber to a section',
    'events:read': 'Pull what a subscription delivers',
    'tenants:manage': 'Register subscribers',
  },
};

/** The shape every language of these texts has. */
export type AccessTexts = typeof EnglishAccess;
