/** Mirrors `RegistrationRouteConstants` of the be contract, as absolute paths. */
export const RegistrationRouteConstants = {
  tenants: '/api/tenants',
  tenantApiKeys: 'api-keys',
  apiKeys: '/api/api-keys',
  contentSources: '/api/content-sources',
  /** Every source of the pool with its sections, last collection and health. */
  contentSourceOverview: '/api/content-sources/overview',
  /** The publishers sources are filed under. */
  contentPublishers: '/api/content-publishers',
  /** The sources the image registers and whether this instance turned each on; an entry's key follows the slash. */
  contentSourceCatalog: '/api/content-sources/catalog',
  posts: '/api/posts',
  pipelines: '/api/pipelines',
  runs: '/api/runs',
  hosts: '/api/hosts',
  subscriptions: '/api/subscriptions',
  /** The media policy of the source images. */
  contentSourceImageSettings: '/api/settings/content-source-images',
  tenantIdParameter: 'tenantId',
  /** The service's status probe; it needs no key. */
  systemStatus: '/api/system/status',
} as const;
