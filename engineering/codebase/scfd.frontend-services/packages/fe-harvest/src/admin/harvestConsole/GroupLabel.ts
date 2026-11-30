import type { SourceGroupModel } from '../../contracts';

/** The name a group goes by where space is tight: its short name when it has one, else its name. */
export function groupLabel(group: Pick<SourceGroupModel, 'name' | 'shortName'>): string {
  return group.shortName?.trim() || group.name;
}
