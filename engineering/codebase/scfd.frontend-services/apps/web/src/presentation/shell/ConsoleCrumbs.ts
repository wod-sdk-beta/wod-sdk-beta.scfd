import type { BreadcrumbItem } from '@wow-two-beta/fe/presentation/nav';
import { readMethodOf, postSourceTypeLabel, type ReadMethod } from '@wow-two-beta/fe-scfd/admin';
import type { PostPublisherModel, PostSourceOverviewModel } from '@wow-two-beta/fe-scfd/contracts';

/**
 * One crumb of the trail. A `glyph` leads the label, and `title` is the hover text that names what the label
 * shortens: the source's name where the label is its type, or the stage's full name where the label is its
 * initials.
 */
export interface TrailItem extends BreadcrumbItem {
  readonly glyph?: ReadMethod | 'publisher';
  readonly title?: string;
}

/** The publisher's crumb: the publisher glyph and its name. A source with no publisher has no such crumb. */
export function publisherCrumbOf(publisher: Pick<PostPublisherModel, 'name'>, href: string): TrailItem {
  return { label: publisher.name, href, glyph: 'publisher' };
}

/**
 * Whether the source's own name labels its crumb: when it is filed under no publisher, or when its publisher holds another
 * source read the same way (two Instagram accounts of one publisher), which the name tells apart. A lone source of its
 * type is labelled by the type.
 */
export function showsNameBesideGlyph(
  source: Pick<PostSourceOverviewModel, 'postSourceId' | 'family' | 'postPublisherId'>,
  publisher: Pick<PostPublisherModel, 'id'> | undefined,
  overviews: readonly Pick<PostSourceOverviewModel, 'postSourceId' | 'family' | 'postPublisherId'>[],
): boolean {
  if (!publisher || !source.postPublisherId) return true;
  const method = readMethodOf(source.family);
  return overviews.some(
    (other) =>
      other.postSourceId !== source.postSourceId &&
      other.postPublisherId === source.postPublisherId &&
      readMethodOf(other.family) === method,
  );
}

/**
 * The source's crumb: its type glyph and a label that is never the glyph alone — the source's name where
 * `showsNameBesideGlyph` says so, else the type's label ("Website", "Instagram"). The hover title is always the name.
 */
export function postSourceCrumbOf(
  source: Pick<PostSourceOverviewModel, 'postSourceId' | 'name' | 'family' | 'postPublisherId'>,
  publisher: Pick<PostPublisherModel, 'id'> | undefined,
  overviews: readonly Pick<PostSourceOverviewModel, 'postSourceId' | 'family' | 'postPublisherId'>[],
  href?: string,
): TrailItem {
  return {
    label: showsNameBesideGlyph(source, publisher, overviews) ? source.name : postSourceTypeLabel(source.family),
    title: source.name,
    glyph: readMethodOf(source.family),
    ...(href ? { href } : {}),
  };
}
