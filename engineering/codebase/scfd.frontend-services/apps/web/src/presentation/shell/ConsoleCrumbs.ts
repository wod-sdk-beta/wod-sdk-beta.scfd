import type { BreadcrumbItem } from '@wow-two-beta/fe/presentation/nav';
import { readMethodOf, postSourceTypeLabel, type ReadMethod } from '@wow-two-beta/fe-scfd/admin';
import type { PostPublisherModel, PostSourceOverviewModel } from '@wow-two-beta/fe-scfd/contracts';

/** One crumb of the trail: a `glyph` leads the label, and `title` is the hover text that names what it shortens. */
export interface TrailItem extends BreadcrumbItem {
  readonly glyph?: ReadMethod | 'publisher';
  readonly title?: string;
}

/** The publisher's crumb: the publisher glyph and its name. A source with no publisher has no such crumb. */
export function publisherCrumbOf(publisher: Pick<PostPublisherModel, 'name'>, href: string): TrailItem {
  return { label: publisher.name, href, glyph: 'publisher' };
}

/** Whether the source's own name labels its crumb, rather than its type. */
export function showsNameBesideGlyph(
  source: Pick<PostSourceOverviewModel, 'postSourceId' | 'type' | 'postPublisherId'>,
  publisher: Pick<PostPublisherModel, 'id'> | undefined,
  overviews: readonly Pick<PostSourceOverviewModel, 'postSourceId' | 'type' | 'postPublisherId'>[],
): boolean {
  if (!publisher || !source.postPublisherId) return true;
  const method = readMethodOf(source.type);
  return overviews.some(
    (other) =>
      other.postSourceId !== source.postSourceId &&
      other.postPublisherId === source.postPublisherId &&
      readMethodOf(other.type) === method,
  );
}

/** The source's crumb: its type glyph and a label never the glyph alone; the hover title is always the name. */
export function postSourceCrumbOf(
  source: Pick<PostSourceOverviewModel, 'postSourceId' | 'name' | 'type' | 'postPublisherId'>,
  publisher: Pick<PostPublisherModel, 'id'> | undefined,
  overviews: readonly Pick<PostSourceOverviewModel, 'postSourceId' | 'type' | 'postPublisherId'>[],
  href?: string,
): TrailItem {
  return {
    label: showsNameBesideGlyph(source, publisher, overviews) ? source.name : postSourceTypeLabel(source.type),
    title: source.name,
    glyph: readMethodOf(source.type),
    ...(href ? { href } : {}),
  };
}
