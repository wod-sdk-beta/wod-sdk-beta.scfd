import {
  type PostSourceOverviewModel,
  PostSourceOverviewState,
  PostSourcePermission,
  PostSourceStatus,
} from '../../contracts';
import { readMethodOf, ReadMethod } from './PostSourceWords';

/** Visible source-channel labels, shared by source cards and the detail header. */
export const PostSourceTypeLabels: Record<ReadMethod, string> = {
  [ReadMethod.Site]: 'Website',
  [ReadMethod.Telegram]: 'Telegram',
  [ReadMethod.Instagram]: 'Instagram',
  [ReadMethod.Social]: 'Social network',
  [ReadMethod.Branch]: 'Branch',
};

/** Names a source's channel without replacing its publisher logo. */
export function postSourceTypeLabel(family: string) {
  return PostSourceTypeLabels[readMethodOf(family)];
}

/** How each unchangeable source state reads in a sentence. @internal */
const NonUpdatableStateWords: Partial<Record<PostSourceStatus, string>> = {
  [PostSourceStatus.Unavailable]: 'unavailable',
  [PostSourceStatus.PreviewUnavailable]: 'unavailable for preview',
  [PostSourceStatus.QuotaExhausted]: 'out of reading quota',
  [PostSourceStatus.Retired]: 'retired',
};

/** The label of each source state that has its own. @internal */
const PostSourceStatusLabels: Partial<Record<PostSourceStatus, string>> = {
  [PostSourceStatus.Paused]: 'Disabled',
  [PostSourceStatus.Unavailable]: 'Unavailable',
  [PostSourceStatus.PreviewUnavailable]: 'Preview unavailable',
  [PostSourceStatus.QuotaExhausted]: 'Quota exhausted',
  [PostSourceStatus.Retired]: 'Retired',
};

/** The label of each overview state that has its own. @internal */
const OverviewStateLabels: Partial<Record<PostSourceOverviewState, string>> = {
  [PostSourceOverviewState.NeedsAttention]: 'Needs attention',
  [PostSourceOverviewState.Collecting]: 'Running',
  [PostSourceOverviewState.Healthy]: 'Idle',
};

/** Only the active/paused gate can be changed; availability states belong to the reader. */
export function postSourcePauseReason(state?: PostSourceStatus, supported = true) {
  if (!supported) return 'Source enablement is unavailable on this server version.';
  if (!state || state === PostSourceStatus.Active || state === PostSourceStatus.Paused) return '';
  const reason = NonUpdatableStateWords[state];
  return `This source is ${reason}. Its reading state cannot be changed here.`;
}

/** Separates source enablement from work currently running and host health. */
export function postSourceStateLabel(source: PostSourceOverviewModel) {
  const stateLabel = source.postSourceStatus && PostSourceStatusLabels[source.postSourceStatus];
  if (stateLabel) return stateLabel;
  if (source.permission === PostSourcePermission.Restricted || source.permission === PostSourcePermission.Denied)
    return 'Access required';
  const overviewLabel = OverviewStateLabels[source.status];
  if (overviewLabel) return overviewLabel;
  if (!source.sections.length) return 'Not configured';
  return source.sections.some((section) => !section.isPaused) ? 'Manual' : 'Sections paused';
}
