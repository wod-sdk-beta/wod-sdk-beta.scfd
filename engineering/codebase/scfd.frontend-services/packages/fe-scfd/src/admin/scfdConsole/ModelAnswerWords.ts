import { AiBrandNames, aiModelLabel, resolveAiBrand } from '@wod-sdk-beta/fe/domain/aiBrands';
import {
  type ProcessedAnswerModel,
  type ProcessedExtractionModel,
  type ProcessedTagsModel,
  ExtractionUseCaseType,
} from '../../contracts';
import { formatShortCount } from '../../to-extract/foundation/formatters/Count';
import { formatLatency } from '../../to-extract/foundation/formatters/Duration';
import { formatMicroUsd } from '../../to-extract/foundation/formatters/Money';
import { formatNumber } from '../../to-extract/foundation/i18n/NumberFormatters';
import { consoleNow } from './ConsoleClock';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import { agoOf, DurationSymbols } from './DateWords';

/** The id of the stored rule that a section implies. @internal */
const SectionImpliedRule = 'section-implied@1';

/** The vendor prefix of a Claude model name. @internal */
const ClaudePrefix = /^claude-/;

/** A brand's name as people write it: `Claude` for a Claude model, else the provider key as given. */
export function providerName(provider?: string, model?: string) {
  const brand = resolveAiBrand({ provider, model });
  return brand ? AiBrandNames[brand] : provider || consoleTexts().processing.answer.unknownProvider;
}

/** A model id as a person reads it: `claude-haiku-5-5` reads `Claude Haiku 5.5`; an unknown id stays as given. */
export function modelLabel(model?: string) {
  return aiModelLabel(model);
}

/** What names an answer's mark: the model label led by the brand unless it starts with it (`OpenAI GPT-5 mini`). */
export function markLabel(provider?: string, model?: string, rule?: string) {
  const { sectionRule, ruleBased } = consoleTexts().processing.answer;
  if (rule) return rule === SectionImpliedRule ? sectionRule : ruleBased;
  const brand = providerName(provider, model);
  const label = modelLabel(model);
  if (!label) return brand;
  return label.toLowerCase().startsWith(brand.toLowerCase()) ? label : `${brand} ${label}`;
}

/** A mark's reading: an image named by its label; the SDK pill declares neither attribute, so both pass through. */
export function markAttrsOf(label: string): Record<string, string> {
  return { role: 'img', 'aria-label': label };
}

/** A model id without the family prefix a tooltip has no room for: `claude-haiku-5-5` reads `haiku-5-5`. */
export function shortModel(model?: string) {
  return model?.replace(ClaudePrefix, '');
}

/** A micro-USD cost in dollars, as short as its size allows: `$0.0003`, `$0.012`, `$1.25`. */
export function costText(costMicroUsd?: number) {
  return costMicroUsd === undefined || costMicroUsd === null
    ? undefined
    : formatMicroUsd(costMicroUsd, consoleTexts().processing.answer.dollars);
}

/** A latency as `850ms` under a second, else `1.8s`. */
export function latencyText(latencyMs?: number) {
  return latencyMs === undefined || latencyMs === null ? undefined : formatLatency(latencyMs, DurationSymbols);
}

/** A token count as short as its size allows: `186`, `1.4k`, `12k`. */
export function tokenCount(count: number) {
  return formatShortCount(count, consoleTexts().processing.answer.thousands);
}

/** An answer's tokens, input and output together: `1.4k tok`; nothing when the inference log recorded none. */
export function tokensText(answer: ProcessedAnswerModel) {
  const { inputTokens, outputTokens } = answer;
  const known = [inputTokens, outputTokens].filter((count): count is number => typeof count === 'number');
  if (!known.length) return undefined;
  return consoleTexts().processing.answer.tokens(tokenCount(known.reduce((sum, count) => sum + count, 0)));
}

/** An answer's tokens split by direction, for a tooltip: `1,240 in · 186 out`. */
export function tokensDetail(answer: Pick<ProcessedAnswerModel, 'inputTokens' | 'outputTokens'>) {
  const { tokensIn, tokensOut } = consoleTexts().processing.answer;
  const count = (tokens: number) => formatNumber(tokens, consoleLocale());
  return [
    typeof answer.inputTokens === 'number' ? tokensIn(count(answer.inputTokens)) : undefined,
    typeof answer.outputTokens === 'number' ? tokensOut(count(answer.outputTokens)) : undefined,
  ]
    .filter(Boolean)
    .join(' · ');
}

/** One answer's provenance in one line: `haiku-5-5 · $0.0003 · 1.8s · 1.4k tok · p2`. */
export function answerLine(answer: ProcessedAnswerModel) {
  if (answer.rule) return markLabel(undefined, undefined, answer.rule);
  return [
    shortModel(answer.model) ?? consoleTexts().processing.answer.noModel,
    costText(answer.costMicroUsd),
    latencyText(answer.latencyMs),
    tokensText(answer),
    answer.promptVersion !== undefined && answer.promptVersion !== null ? `p${answer.promptVersion}` : undefined,
  ]
    .filter(Boolean)
    .join(' · ');
}

/** When a card was last answered: the later of its tags' and extraction's answers. */
export function answeredAt(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  return [tags.answer.answeredAt, extraction?.answer.answeredAt]
    .filter((value): value is string => !!value)
    .sort()
    .at(-1);
}

/** The brand mark tooltip's lines: one per answer, the pass named first, then `answered 3 hours ago`. */
export function provenanceLines(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel, now = consoleNow()) {
  const texts = consoleTexts().processing.answer;
  const lines = [texts.tagsLine(answerLine(tags.answer))];
  if (extraction) {
    const isListing = extraction.useCaseType === ExtractionUseCaseType.ExtractListing;
    lines.push((isListing ? texts.listingLine : texts.eventLine)(answerLine(extraction.answer)));
  }
  const answered = answeredAt(tags, extraction);
  if (answered) lines.push(texts.answered(agoOf(answered, now)));
  return lines;
}

/** Shows the model that tagged or extracted the post, or the stored rule for a rule-only card. */
export function cardAnswer(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  if (tags.answer.provider || tags.answer.model) return tags.answer;
  const extracted = extraction?.answer;
  return extracted?.provider || extracted?.model ? extracted : tags.answer;
}
