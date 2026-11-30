import type { BreadcrumbItem } from '@wow-two-beta/fe/presentation/nav';
import { groupLabel, readMethodOf, sourceTypeLabel, type ReadMethod } from '@wow-two-beta/fe-scfd/admin';
import type { SourceGroupModel, SourceOverviewModel } from '@wow-two-beta/fe-scfd/contracts';

/**
 * One crumb of the trail. A `glyph` leads the label, and `title` is the hover text that names what the label
 * shortens: the group's full name, the source's name where the label is its type, or the stage's full name where
 * the label is its initials.
 */
export interface TrailItem extends BreadcrumbItem {
  readonly glyph?: ReadMethod | 'group';
  readonly title?: string;
}

/**
 * The group's crumb: the group glyph and its short label, the full name as its hover title when the label is shorter.
 * A source with no group has no such crumb.
 */
export function groupCrumbOf(group: Pick<SourceGroupModel, 'name' | 'shortName'>, href: string): TrailItem {
  const label = groupLabel(group);
  return { label, href, glyph: 'group', ...(label === group.name ? {} : { title: group.name }) };
}

/**
 * Whether the source's own name labels its crumb: when it is filed under no group, or when its group holds another
 * source read the same way (two Instagram accounts of one publisher), which the name tells apart. A lone source of its
 * type is labelled by the type.
 */
export function showsNameBesideGlyph(
  source: Pick<SourceOverviewModel, 'sourceId' | 'family' | 'groupId'>,
  group: Pick<SourceGroupModel, 'id'> | undefined,
  overviews: readonly Pick<SourceOverviewModel, 'sourceId' | 'family' | 'groupId'>[],
): boolean {
  if (!group || !source.groupId) return true;
  const method = readMethodOf(source.family);
  return overviews.some(
    (other) =>
      other.sourceId !== source.sourceId && other.groupId === source.groupId && readMethodOf(other.family) === method,
  );
}

/**
 * The source's crumb: its type glyph and a label that is never the glyph alone — the source's name where
 * `showsNameBesideGlyph` says so, else the type's label ("Website", "Instagram"). The hover title is always the name.
 */
export function sourceCrumbOf(
  source: Pick<SourceOverviewModel, 'sourceId' | 'name' | 'family' | 'groupId'>,
  group: Pick<SourceGroupModel, 'id'> | undefined,
  overviews: readonly Pick<SourceOverviewModel, 'sourceId' | 'family' | 'groupId'>[],
  href?: string,
): TrailItem {
  return {
    label: showsNameBesideGlyph(source, group, overviews) ? source.name : sourceTypeLabel(source.family),
    title: source.name,
    glyph: readMethodOf(source.family),
    ...(href ? { href } : {}),
  };
}
