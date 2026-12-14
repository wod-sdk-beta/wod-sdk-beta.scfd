import { type ContentSourceOverviewModel, ContentSourceOverviewState, ContentSourceStatus } from '../../contracts';
import { readMethodOf, ReadMethod } from './ContentSourceWords';

/** Visible source-channel labels, shared by source cards and the detail header. */
export const PlatformInstanceTypeLabels: Record<ReadMethod, string> = {
  [ReadMethod.Site]: 'Website',
  [ReadMethod.Telegram]: 'Telegram',
  [ReadMethod.Instagram]: 'Instagram',
  [ReadMethod.Social]: 'Social network',
  [ReadMethod.Branch]: 'Branch',
};

/** Names a source's channel without replacing its publisher logo. */
export function platformInstanceTypeLabel(platformInstanceType: string) {
  return PlatformInstanceTypeLabels[readMethodOf(platformInstanceType)];
}

/** How each unchangeable source state reads in a sentence. @internal */
const NonUpdatableStateWords: Partial<Record<ContentSourceStatus, string>> = {
  [ContentSourceStatus.Unavailable]: 'unavailable',
  [ContentSourceStatus.PreviewUnavailable]: 'unavailable for preview',
  [ContentSourceStatus.QuotaExhausted]: 'out of reading quota',
  [ContentSourceStatus.Retired]: 'retired',
};

/** The label of each source state that has its own. @internal */
const ContentSourceStatusLabels: Partial<Record<ContentSourceStatus, string>> = {
  [ContentSourceStatus.Paused]: 'Disabled',
  [ContentSourceStatus.Unavailable]: 'Unavailable',
  [ContentSourceStatus.PreviewUnavailable]: 'Preview unavailable',
  [ContentSourceStatus.QuotaExhausted]: 'Quota exhausted',
  [ContentSourceStatus.Retired]: 'Retired',
};

/** The label of each overview state that has its own. @internal */
const OverviewStateLabels: Partial<Record<ContentSourceOverviewState, string>> = {
  [ContentSourceOverviewState.NeedsAttention]: 'Needs attention',
  [ContentSourceOverviewState.Collecting]: 'Running',
  [ContentSourceOverviewState.Healthy]: 'Idle',
};

/** Says why a source's state is not plain enabled or disabled; empty when it is. */
export function contentSourcePauseReason(state?: ContentSourceStatus, supported = true) {
  if (!supported) return 'Source enablement is unavailable on this server version.';
  if (!state || state === ContentSourceStatus.Active || state === ContentSourceStatus.Paused) return '';
  const reason = NonUpdatableStateWords[state];
  return `This source is ${reason}. Its reading state cannot be changed here.`;
}

/** Separates source enablement from work currently running and host health. */
export function contentSourceStateLabel(source: ContentSourceOverviewModel) {
  const stateLabel = source.contentSourceStatus && ContentSourceStatusLabels[source.contentSourceStatus];
  if (stateLabel) return stateLabel;
  const overviewLabel = OverviewStateLabels[source.status];
  if (overviewLabel) return overviewLabel;
  if (!source.sections.length) return 'Not configured';
  return source.sections.some((section) => !section.isPaused) ? 'Manual' : 'Sections paused';
}
