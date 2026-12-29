import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ActionStore } from './ActionStore';
import { consoleTexts } from './ConsoleLanguage';
import type { ConsolePool } from './ConsolePool';

/** The longest subscriber slug the server takes (characters). @internal */
const SlugMaxLength = 63;

/** A combining mark or an apostrophe, which a slug drops rather than splits on. @internal */
const SlugDroppedMarks = /[\u0300-\u036f'`’‘ʻʼ]/g;

/** A run of characters a slug does not take. @internal */
const NonSlugRuns = /[^a-z0-9]+/g;

/** The hyphens at either end of a slug. @internal */
const EdgeHyphens = /^-+|-+$/g;

/** The subscription a tenant takes on a pipeline. */
export interface SubscriptionDraft {
  readonly tenantId: string;
  readonly pipelineId: string;
  readonly tag?: string;
}

/** A subscriber's slug from its name: lowercase letters and digits, every other run one hyphen. @internal */
function slugOf(name: string) {
  return name
    .normalize('NFKD')
    .toLowerCase()
    .replace(SlugDroppedMarks, '')
    .replace(NonSlugRuns, '-')
    .replace(EdgeHyphens, '')
    .slice(0, SlugMaxLength)
    .replace(EdgeHyphens, '');
}

/** The workspace's subscribers and what they follow. */
export function createSubscribersStore(pool: ConsolePool, { mutate }: ActionStore) {
  const { data: tenants } = pool.tenants;

  function registerTenant(name: string) {
    const slug = slugOf(name);
    return mutate(
      async (api, signal) => {
        if (!slug)
          return ResultExtensions.fail(
            ApiFailureFactory.create('validation', undefined, { detail: consoleTexts().subscribers.nameNeedsLatin }),
          );
        const result = await api.registerTenant({ slug, name }, signal);
        if (result.ok && !signal.aborted) tenants.value = [...tenants.value, result.value];
        return result;
      },
      () => consoleTexts().subscribers.registered,
    );
  }

  function subscribe(draft: SubscriptionDraft) {
    const tag = draft.tag?.trim();
    return mutate(
      (api, signal) =>
        api.subscribe(
          {
            tenantId: draft.tenantId,
            pipelineId: draft.pipelineId,
            schema: 'wod.event.v1',
            ...(tag ? { filterKey: `tag:${tag}` } : {}),
          },
          signal,
        ),
      () => consoleTexts().subscribers.subscriptions.created,
    );
  }

  return { registerTenant, subscribe };
}
