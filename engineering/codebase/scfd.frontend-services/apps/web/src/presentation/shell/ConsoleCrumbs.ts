import type { BreadcrumbItem } from '@wod-sdk-beta/fe/presentation/nav';
import { readMethodOf, platformInstanceTypeLabel, type ReadMethod } from '@wod-sdk-beta/fe-scfd/admin';
import type { ContentPublisherModel, ContentSourceOverviewModel } from '@wod-sdk-beta/fe-scfd/contracts';

/** One crumb of the trail: a `glyph` leads the label, and `title` is the hover text that names what it shortens. */
export interface TrailItem extends BreadcrumbItem {
  readonly glyph?: ReadMethod | 'publisher';
  readonly title?: string;
}

/** The publisher's crumb: the publisher glyph and its name. A source with no publisher has no such crumb. */
export function publisherCrumbOf(publisher: Pick<ContentPublisherModel, 'name'>, href: string): TrailItem {
  return { label: publisher.name, href, glyph: 'publisher' };
}

/** Whether the source's own name labels its crumb, rather than its type. */
export function showsNameBesideGlyph(
  source: Pick<ContentSourceOverviewModel, 'contentSourceId' | 'platformInstanceType' | 'contentPublisherId'>,
  publisher: Pick<ContentPublisherModel, 'id'> | undefined,
  overviews: readonly Pick<
    ContentSourceOverviewModel,
    'contentSourceId' | 'platformInstanceType' | 'contentPublisherId'
  >[],
): boolean {
  if (!publisher || !source.contentPublisherId) return true;
  const method = readMethodOf(source.platformInstanceType);
  return overviews.some(
    (other) =>
      other.contentSourceId !== source.contentSourceId &&
      other.contentPublisherId === source.contentPublisherId &&
      readMethodOf(other.platformInstanceType) === method,
  );
}

/** The source's crumb: its type glyph and a label never the glyph alone; the hover title is always the name. */
export function contentSourceCrumbOf(
  source: Pick<ContentSourceOverviewModel, 'contentSourceId' | 'name' | 'platformInstanceType' | 'contentPublisherId'>,
  publisher: Pick<ContentPublisherModel, 'id'> | undefined,
  overviews: readonly Pick<
    ContentSourceOverviewModel,
    'contentSourceId' | 'platformInstanceType' | 'contentPublisherId'
  >[],
  href?: string,
): TrailItem {
  return {
    label: showsNameBesideGlyph(source, publisher, overviews)
      ? source.name
      : platformInstanceTypeLabel(source.platformInstanceType),
    title: source.name,
    glyph: readMethodOf(source.platformInstanceType),
    ...(href ? { href } : {}),
  };
}
