/** Mirrors `ScfdScopeConstants` and `ApiKeyConstants` of the be contract. */
export const ScfdScopeConstants = {
  tenantsManage: 'tenants:manage',
  contentSourcesManage: 'sources:manage',
  pipelinesRead: 'pipelines:read',
  pipelinesRun: 'pipelines:run',
  pipelinesManage: 'pipelines:manage',
  subscriptionsManage: 'subscriptions:manage',
  eventsRead: 'events:read',
  linksSubmit: 'links:submit',
  entriesWrite: 'entries:write',
  postsRead: 'posts:read',
} as const;

/** One scope a session may act under. */
export type ScfdScope = (typeof ScfdScopeConstants)[keyof typeof ScfdScopeConstants];

/** The header an API key travels in, and the marker every SCFD secret starts with. */
export const ApiKeyConstants = {
  headerName: 'X-Api-Key',
  marker: 'hv_',
} as const;
