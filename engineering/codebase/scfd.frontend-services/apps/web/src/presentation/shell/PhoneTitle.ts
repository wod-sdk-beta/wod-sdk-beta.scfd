import { Glyph } from '@wod-sdk-beta/fe-scfd/admin';
import { shellTexts } from '../../application/language/ShellLanguage';
import type { TrailItem } from './ConsoleCrumbs';
import { ContentSourceRoutes } from './ConsoleDestinations';

/** The index of the source crumb when a publisher crumb precedes it. @internal */
const PublisherContentSourceCrumb = 2;

/** What the phone trail rule reads from the current page. */
export interface PhoneTitleInput {
  readonly routeName: string;
  /** The current source's name, when the console has loaded it. */
  readonly sourceName?: string;
  /** The open post's title, when the page has set one. */
  readonly postTitle?: string;
  /** The trail the bar shows on a tablet or desktop: page › publisher › source › tab › post. */
  readonly crumbs: readonly TrailItem[];
}

const PostRoutes: readonly string[] = ['source-post', 'source-processed-post'];

/** The short trail a phone's top bar shows, empty when there is no trail. */
export function phoneTrailOf(input: PhoneTitleInput): readonly TrailItem[] {
  const { crumbs } = input;
  if (crumbs.length === 0) return [];
  const isPost = PostRoutes.includes(input.routeName);
  if (isPost || (ContentSourceRoutes as readonly string[]).includes(input.routeName)) {
    const publisher = crumbs[1]?.glyph === Glyph.Publisher ? crumbs[1] : undefined;
    const source = crumbs[publisher ? PublisherContentSourceCrumb : 1];
    if (source) {
      if (isPost) return [source, { label: input.postTitle || shellTexts().post }];
      return publisher ? [publisher, source] : [source];
    }
  }
  return [{ label: crumbs[crumbs.length - 1]?.label ?? '' }];
}
