import { SourceRoutes } from './ConsoleDestinations';

/** What the phone title rule reads from the current page. */
export interface PhoneTitleInput {
  readonly routeName: string;
  /** The current source's name, when the console has loaded it. */
  readonly sourceName?: string;
  /** The open post's title, when the page has set one. */
  readonly postTitle?: string;
  /** The trail the bar shows on a tablet or desktop. */
  readonly crumbs: readonly { readonly label: string | number }[];
}

const PostRoutes: readonly string[] = ['source-post', 'source-processed-post'];

/**
 * The one title a phone's top bar shows: a source's page or tab names the source, a post names the post, any other
 * page its own name (the last crumb). Never a tab's name; empty when there is no trail.
 */
export function phoneTitleOf(input: PhoneTitleInput): string {
  if (input.crumbs.length === 0) return '';
  if (PostRoutes.includes(input.routeName)) return input.postTitle || 'Post';
  if ((SourceRoutes as readonly string[]).includes(input.routeName)) return input.sourceName || 'Source';
  return String(input.crumbs[input.crumbs.length - 1]?.label ?? '');
}
