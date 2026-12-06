import {
  type PostSourceOverviewModel,
  PostSourceOverviewState,
  PostSourcePermission,
  PostSourceState,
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
const UnchangeableStateWords: Partial<Record<PostSourceState, string>> = {
  [PostSourceState.Unavailable]: 'unavailable',
  [PostSourceState.PreviewUnavailable]: 'unavailable for preview',
  [PostSourceState.QuotaExhausted]: 'out of reading quota',
  [PostSourceState.Retired]: 'retired',
};

/** The label of each source state that has its own. @internal */
const PostSourceStateLabels: Partial<Record<PostSourceState, string>> = {
  [PostSourceState.Paused]: 'Disabled',
  [PostSourceState.Unavailable]: 'Unavailable',
  [PostSourceState.PreviewUnavailable]: 'Preview unavailable',
  [PostSourceState.QuotaExhausted]: 'Quota exhausted',
  [PostSourceState.Retired]: 'Retired',
};

/** The label of each overview state that has its own. @internal */
const OverviewStateLabels: Partial<Record<PostSourceOverviewState, string>> = {
  [PostSourceOverviewState.NeedsAttention]: 'Needs attention',
  [PostSourceOverviewState.Collecting]: 'Running',
  [PostSourceOverviewState.Healthy]: 'Idle',
};

/** Only the active/paused gate can be changed; availability states belong to the reader. */
export function postSourcePauseReason(state?: PostSourceState, supported = true) {
  if (!supported) return 'Source enablement is unavailable on this server version.';
  if (!state || state === PostSourceState.Active || state === PostSourceState.Paused) return '';
  const reason = UnchangeableStateWords[state];
  return `This source is ${reason}. Its reading state cannot be changed here.`;
}

/** Separates source enablement from work currently running and host health. */
export function postSourceStateLabel(source: PostSourceOverviewModel) {
  const stateLabel = source.postSourceState && PostSourceStateLabels[source.postSourceState];
  if (stateLabel) return stateLabel;
  if (source.permission === PostSourcePermission.Restricted || source.permission === PostSourcePermission.Denied)
    return 'Access required';
  const overviewLabel = OverviewStateLabels[source.state];
  if (overviewLabel) return overviewLabel;
  if (!source.sections.length) return 'Not configured';
  return source.sections.some((section) => !section.isPaused) ? 'Manual' : 'Sections paused';
}
