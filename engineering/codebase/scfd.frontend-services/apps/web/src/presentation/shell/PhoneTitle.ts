import { Glyph } from '@wow-two-beta/fe-scfd/admin';
import type { TrailItem } from './ConsoleCrumbs';
import { SourceRoutes } from './ConsoleDestinations';

/** The index of the source crumb when a group crumb precedes it. @internal */
const GroupedSourceCrumb = 2;

/** What the phone trail rule reads from the current page. */
export interface PhoneTitleInput {
  readonly routeName: string;
  /** The current source's name, when the console has loaded it. */
  readonly sourceName?: string;
  /** The open post's title, when the page has set one. */
  readonly postTitle?: string;
  /** The trail the bar shows on a tablet or desktop: page › group › source › tab › post. */
  readonly crumbs: readonly TrailItem[];
}

const PostRoutes: readonly string[] = ['source-post', 'source-processed-post'];

/**
 * The short trail a phone's top bar shows. A source's page or tab shows its group (when it has one) and the source,
 * each with its glyph, never the page root or a tab; a post shows the source, linked, then the post's title; any other
 * page its own name (the last crumb), plain. Empty when there is no trail.
 */
export function phoneTrailOf(input: PhoneTitleInput): readonly TrailItem[] {
  const { crumbs } = input;
  if (crumbs.length === 0) return [];
  const isPost = PostRoutes.includes(input.routeName);
  if (isPost || (SourceRoutes as readonly string[]).includes(input.routeName)) {
    const group = crumbs[1]?.glyph === Glyph.Group ? crumbs[1] : undefined;
    const source = crumbs[group ? GroupedSourceCrumb : 1];
    if (source) {
      if (isPost) return [source, { label: input.postTitle || 'Post' }];
      return group ? [group, source] : [source];
    }
  }
  return [{ label: crumbs[crumbs.length - 1]?.label ?? '' }];
}
