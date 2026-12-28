import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import type {
  ContentSourcePostQuery,
  ContentSourceProcessedQuery,
  PostModel,
  PostRevisionModel,
} from '../../contracts';
import type { ConsoleClientRead } from './ConsoleClientRead';

/** A post opened in full: its facts and its revisions, newest first, or none when they could not be read. */
export interface PostDetails {
  readonly post: PostModel;
  readonly revisions: readonly PostRevisionModel[] | undefined;
}

/** Reads a source's posts, as captured and as the AI passes made them; the views keep what they read. */
export function createPostsStore(read: ConsoleClientRead) {
  return {
    /** Reads one page of a source's posts. */
    queryContentSourcePosts: (contentSourceId: string, query: ContentSourcePostQuery, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.queryContentSourcePosts(contentSourceId, query, reading)),
    /** Reads one page of a source's processed posts. */
    queryContentSourceProcessed: (contentSourceId: string, query: ContentSourceProcessedQuery, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.queryContentSourceProcessed(contentSourceId, query, reading)),
    /** Reads one processed post in full: its tags, extraction with quotes, and each AI pass. */
    readContentSourceProcessedPost: (contentSourceId: string, postId: string, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.getContentSourceProcessedPost(contentSourceId, postId, reading)),
    /** Reads a post's facts and revisions together; revisions that could not be read stay undefined. */
    readPost: (postId: string, signal?: AbortSignal): Promise<Result<PostDetails, ApiFailure>> =>
      read(signal, async (api, reading) => {
        const [post, revisions] = await Promise.all([
          api.getPost(postId, reading),
          api.listPostRevisions(postId, reading),
        ]);
        if (!post.ok) return post;
        return ResultExtensions.ok({ post: post.value, revisions: revisions.ok ? revisions.value : undefined });
      }),
    /** Reads derived output for the post's captures from this source. */
    readPostProcessing: (contentSourceId: string, postId: string, signal?: AbortSignal) =>
      read(signal, (api, reading) => api.listPostProcessing(postId, reading, contentSourceId)),
  };
}
