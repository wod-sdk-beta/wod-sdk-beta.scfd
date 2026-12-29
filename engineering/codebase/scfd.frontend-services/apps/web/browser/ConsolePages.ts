/** Every page of the console over the demo, by a name a failure can be read by. */

export const idOf = (end: string) => `00000000-0000-4000-8000-000000000${end}`;
const source = `/sources/${idOf('200')}`;
const pipeline = `/pipelines/${idOf('008')}`;
const stage = `${pipeline}/stages/postContentProcessing`;

/** A page of each route of `Routes.ts`, over demo ids; the post `066` is the one whose tags SCFD gave up on. */
export const ConsolePages = {
  home: '/',
  sources: '/sources',
  available: '/available',
  source,
  'source posts': `${source}/posts`,
  'source post': `${source}/posts/${idOf('052')}`,
  'source processed': `${source}/processed`,
  'processed post': `${source}/processed/${idOf('052')}`,
  'parked post': `${source}/processed/${idOf('066')}`,
  'source runs': `${source}/runs`,
  'source pipelines': `${source}/pipelines`,
  'source run': `/sources/${idOf('203')}/pipelines/${idOf('089')}`,
  'source settings': `${source}/settings`,
  pipelines: '/pipelines',
  pipeline,
  'pipeline logs': `${pipeline}/logs`,
  'pipeline discoveries': `${pipeline}/discoveries`,
  'pipeline run': `${pipeline}/runs/${idOf('089')}`,
  'unknown run': '/runs/nobody',
  'preview stage': `${pipeline}/stages/postPreviewCapture`,
  'follow-up stage': `${pipeline}/stages/postFollowUpCapture`,
  stage,
  'stage logs': `${stage}/logs`,
  'stage discoveries': `${stage}/discoveries`,
  'stage run': `${stage}/runs/${idOf('089')}`,
  subjects: '/subjects',
  subject: `/subjects/${idOf('900')}`,
  subscribers: '/subscribers',
  access: '/access',
  media: '/settings/media',
} as const;
