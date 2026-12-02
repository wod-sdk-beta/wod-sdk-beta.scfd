import { type SourceOverviewModel, SourceOverviewState, SourcePermission, SourceState } from '../../contracts';
import { readMethodOf, ReadMethod } from './SourceWords';

/** Visible source-channel labels, shared by source cards and the detail header. */
export const SourceTypeLabels: Record<ReadMethod, string> = {
  [ReadMethod.Site]: 'Website',
  [ReadMethod.Telegram]: 'Telegram',
  [ReadMethod.Instagram]: 'Instagram',
  [ReadMethod.Social]: 'Social network',
  [ReadMethod.Branch]: 'Branch',
};

/** Names a source's channel without replacing its publisher logo. */
export function sourceTypeLabel(family: string) {
  return SourceTypeLabels[readMethodOf(family)];
}

/** How each unchangeable source state reads in a sentence. @internal */
const UnchangeableStateWords: Partial<Record<SourceState, string>> = {
  [SourceState.Unavailable]: 'unavailable',
  [SourceState.PreviewUnavailable]: 'unavailable for preview',
  [SourceState.QuotaExhausted]: 'out of reading quota',
  [SourceState.Retired]: 'retired',
};

/** The label of each source state that has its own. @internal */
const SourceStateLabels: Partial<Record<SourceState, string>> = {
  [SourceState.Paused]: 'Disabled',
  [SourceState.Unavailable]: 'Unavailable',
  [SourceState.PreviewUnavailable]: 'Preview unavailable',
  [SourceState.QuotaExhausted]: 'Quota exhausted',
  [SourceState.Retired]: 'Retired',
};

/** The label of each overview state that has its own. @internal */
const OverviewStateLabels: Partial<Record<SourceOverviewState, string>> = {
  [SourceOverviewState.NeedsAttention]: 'Needs attention',
  [SourceOverviewState.Collecting]: 'Running',
  [SourceOverviewState.Healthy]: 'Idle',
};

/** Only the active/paused gate can be changed; availability states belong to the reader. */
export function sourcePauseReason(state?: SourceState, supported = true) {
  if (!supported) return 'Source enablement is unavailable on this server version.';
  if (!state || state === SourceState.Active || state === SourceState.Paused) return '';
  const reason = UnchangeableStateWords[state];
  return `This source is ${reason}. Its reading state cannot be changed here.`;
}

/** Separates source enablement from work currently running and host health. */
export function sourceStateLabel(source: SourceOverviewModel) {
  const stateLabel = source.sourceState && SourceStateLabels[source.sourceState];
  if (stateLabel) return stateLabel;
  if (source.permission === SourcePermission.Restricted || source.permission === SourcePermission.Denied)
    return 'Access required';
  const overviewLabel = OverviewStateLabels[source.state];
  if (overviewLabel) return overviewLabel;
  if (!source.sections.length) return 'Not configured';
  return source.sections.some((section) => !section.paused) ? 'Manual' : 'Sections paused';
}
