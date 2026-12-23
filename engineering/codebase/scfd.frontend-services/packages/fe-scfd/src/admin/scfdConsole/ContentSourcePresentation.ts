import {
  type ContentSourceOverviewModel,
  ContentSourceOverviewState,
  ContentSourceStatus,
  RunStatus,
} from '../../contracts';
import { readMethodOf, ReadMethod } from './ContentSourceWords';

/** The state label of a source whose package this host has not loaded. @internal */
const UnavailableLabel = 'Not available';

/** Why such a source runs nothing. @internal */
const UnavailableReason = 'This host has not loaded the package that reads this source. Collected posts stay readable.';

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

/** Why this host cannot run a source; empty when it can, or while the source is not read. */
export function contentSourceUnavailableReason(source?: Pick<ContentSourceOverviewModel, 'isAvailable'>) {
  return source && !source.isAvailable ? UnavailableReason : '';
}

/** The state a source counts under in filters and counts of what runs; none for an unavailable source. */
export function contentSourceRunState(source: ContentSourceOverviewModel) {
  return source.isAvailable ? source.status : undefined;
}

/** A source's last collection; an unavailable source's unfinished run gives way to its last success. */
export function contentSourceLastCollection(source: ContentSourceOverviewModel) {
  const last = source.lastPostFollowUpCapture;
  const unfinished = last?.status === RunStatus.Running || last?.status === RunStatus.Queued;
  return source.isAvailable || !unfinished ? last : source.lastSuccessfulPostFollowUpCapture;
}

/** Names a source's state: unavailability first, then enablement, then what it is doing. */
export function contentSourceStateLabel(source: ContentSourceOverviewModel) {
  if (!source.isAvailable) return UnavailableLabel;
  const stateLabel = source.contentSourceStatus && ContentSourceStatusLabels[source.contentSourceStatus];
  if (stateLabel) return stateLabel;
  const overviewLabel = OverviewStateLabels[source.status];
  if (overviewLabel) return overviewLabel;
  if (!source.sections.length) return 'Not configured';
  return source.sections.some((section) => !section.isPaused) ? 'Manual' : 'Sections paused';
}
