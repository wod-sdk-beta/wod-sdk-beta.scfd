import {
  DateRoleType,
  DeliveryEventType,
  PostType,
  SubscriptionType,
  type DeliveryEvent,
  type PostModel,
  type SubscriptionModel,
} from '@wod-sdk-beta/fe-scfd/contracts';

/** The schema of a demo event's `data`, the one the demo's subscriptions declare. */
const EventSchema = 'wod.event.v1';

/** A post of the demo with the pipeline that found it. */
export interface DemoDeliveredPost {
  readonly post: PostModel;
  readonly pipelineId: string;
}

/** The post as a `wod.event.v1` payload. */
function eventPayloadOf({ id, revision, status, base, links, fieldSources }: PostModel) {
  const dateOf = (roleType: DateRoleType) => {
    const date = base.dates?.find((item) => item.roleType === roleType);
    return date && { value: date.value, precisionLevel: date.precisionLevel, certaintyType: 'stated' };
  };
  return {
    schema: EventSchema,
    title: base.title,
    description: base.text,
    starts: dateOf(DateRoleType.Start),
    ends: dateOf(DateRoleType.End),
    deadlines: [],
    postedAt: base.postedAt,
    place: base.location,
    offers: base.prices ?? [],
    contacts: base.contacts ?? [],
    sourceTags: base.sourceTags ?? [],
    contentLinks: base.links ?? [],
    media: base.media ?? [],
    language: base.language,
    postId: id,
    revision,
    status,
    links,
    fieldSources,
  };
}

/** A subscription's delivery log: one `post.new` for each event post it follows. */
export function demoDeliveryLog(
  subscription: SubscriptionModel,
  posts: readonly DemoDeliveredPost[],
  eventId: () => string,
): readonly DeliveryEvent[] {
  const { id, type, pipelineId, rules, context } = subscription;
  const isFollowed = (entry: DemoDeliveredPost) =>
    type === SubscriptionType.Channel
      ? entry.pipelineId === pipelineId
      : (entry.post.base.tags?.some(({ tag }) => rules.includes(tag)) ?? false);
  return posts
    .filter((entry) => entry.post.base.type === PostType.Event && isFollowed(entry))
    .map(({ post }) => ({
      eventId: eventId(),
      itemId: `${post.id}:${post.revision}:${DeliveryEventType.PostNew}`,
      subscriptionId: id,
      ...(pipelineId ? { pipelineId } : {}),
      type: DeliveryEventType.PostNew,
      postId: post.id,
      revision: post.revision,
      occurredAtUtc: post.firstSeenAtUtc,
      linkId: post.links[0]!.id,
      context,
      data: eventPayloadOf(post),
    }));
}

/** How far a subscription's reader got in its log, and when. */
export interface DemoReader {
  readonly at: string;
  readonly position: number;
}

/** The subscription with what its reader has not read yet; one without a reader was never read. */
export function withDemoLag(
  subscription: SubscriptionModel,
  log: readonly DeliveryEvent[],
  reader?: DemoReader,
): SubscriptionModel {
  const waiting = log.slice(reader?.position ?? 0);
  return {
    ...subscription,
    ...(reader ? { lastReadAtUtc: reader.at } : {}),
    pending: waiting.length,
    hasMorePending: false,
    ...(waiting[0] ? { oldestPendingAtUtc: waiting[0].occurredAtUtc } : {}),
  };
}

/** The cursor after the first `position` events of a subscription's log. */
export function demoCursorOf(subscriptionId: string, position: number) {
  return btoa(`${subscriptionId}:${position}`);
}

/** The position a cursor names, 0 for none; undefined when it is malformed or another subscription's. */
export function readDemoCursor(subscriptionId: string, cursor: string | null): number | undefined {
  if (!cursor) return 0;
  let text: string;
  try {
    text = atob(cursor);
  } catch {
    return undefined;
  }
  const [owner, position, ...rest] = text.split(':');
  return owner === subscriptionId && !rest.length && /^\d+$/.test(position ?? '') ? Number(position) : undefined;
}
