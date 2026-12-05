/** Mirrors `RegistrationRouteConstants` of the be contract, as absolute paths. */
export const RegistrationRouteConstants = {
  tenants: '/api/tenants',
  tenantApiKeys: 'api-keys',
  apiKeys: '/api/api-keys',
  postSources: '/api/post-sources',
  /** Every source of the pool with its sections, last collection and health. */
  postSourceOverview: '/api/post-sources/overview',
  /** The publishers sources are filed under. */
  postPublishers: '/api/post-publishers',
  /** The sources the image registers and whether this instance turned each on; an entry's key follows the slash. */
  postSourceCatalog: '/api/post-sources/catalog',
  posts: '/api/posts',
  pipelines: '/api/pipelines',
  runs: '/api/runs',
  hosts: '/api/hosts',
  subscriptions: '/api/subscriptions',
  /** The media policy of the source images. */
  postSourceImageSettings: '/api/settings/post-source-images',
  tenantIdParameter: 'tenantId',
  /** The service's status probe; it needs no key. */
  systemStatus: '/api/system/status',
} as const;
