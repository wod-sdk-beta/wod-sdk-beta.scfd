import { type ContentSourceOverviewModel, ContentSourceCollectionStatus, ContentSourceStatus } from '../../contracts';
import { codeToWords } from '../../to-extract/foundation/formatters/Text';
import { isActiveRun } from './ConsoleFormat';
import { consoleTable, consoleTexts } from './ConsoleLanguage';
import { readMethodOf, ReadMethod } from './ContentSourceWords';

/** Visible source-channel labels, shared by source cards and the detail header. */
export const PlatformInstanceTypeLabels: Record<ReadMethod, string> = consoleTable((texts) => texts.sources.platforms);

/** Names a source's channel without replacing its publisher logo. */
export function platformInstanceTypeLabel(platformInstanceType: string) {
  return PlatformInstanceTypeLabels[readMethodOf(platformInstanceType)];
}

/** Says why a source's state is not plain enabled; empty when it is. */
export function contentSourcePauseReason(state: ContentSourceStatus) {
  if (state === ContentSourceStatus.Active) return '';
  const { pauseReasons, pauseReasonOther } = consoleTexts().sources;
  const reasons: Partial<Record<ContentSourceStatus, string>> = pauseReasons;
  return reasons[state] ?? pauseReasonOther(codeToWords(state));
}

/** Why this host cannot run a source; empty when it can, or while the source is not read. */
export function contentSourceUnavailableReason(source?: Pick<ContentSourceOverviewModel, 'isAvailable'>) {
  return source && !source.isAvailable ? consoleTexts().sources.unavailableReason : '';
}

/** The state a source counts under in filters and counts of what runs; none for an unavailable source. */
export function contentSourceRunState(source: ContentSourceOverviewModel) {
  return source.isAvailable ? source.status : undefined;
}

/** A source's last collection; an unavailable source's unfinished run gives way to its last success. */
export function contentSourceLastCollection(source: ContentSourceOverviewModel) {
  const last = source.lastPostFollowUpCapture;
  return source.isAvailable || !last || !isActiveRun(last) ? last : source.lastSuccessfulPostFollowUpCapture;
}

/** Names a source's state: unavailability first, then enablement, then what it is doing. */
export function contentSourceStateLabel(source: ContentSourceOverviewModel) {
  const { states, sourceStates, overviewStates } = consoleTexts().sources;
  if (!source.isAvailable) return states.notAvailable;
  const ownLabels: Partial<Record<ContentSourceStatus, string>> = sourceStates;
  const stateLabel = ownLabels[source.contentSourceStatus];
  if (stateLabel) return stateLabel;
  const overviewLabels: Partial<Record<ContentSourceCollectionStatus, string>> = overviewStates;
  const overviewLabel = overviewLabels[source.status];
  if (overviewLabel) return overviewLabel;
  if (!source.sections.length) return states.notConfigured;
  return source.sections.some((section) => !section.isPaused) ? states.manual : states.sectionsPaused;
}
