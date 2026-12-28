import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import {
  type ProcessedExtractionModel,
  type ProcessedTagsModel,
  DateCertaintyType,
  PostSubjectType,
  RentalTermStatus,
} from '../../contracts';

/** The words of each subject type a tags answer names. @internal */
const SubjectTypeWords: Record<string, string> = {
  [PostSubjectType.Event]: 'event',
  [PostSubjectType.Listing]: 'listing',
  [PostSubjectType.None]: 'other post',
  [PostSubjectType.Unsure]: 'unsure',
};

/** The words of a tags answer's subject type. */
export function subjectTypeWords(type?: PostSubjectType) {
  return type ? (SubjectTypeWords[type] ?? type) : 'no type';
}

/** The fields the model or the checks were unsure of, each once: tags first, then extraction. */
export function unsureFields(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  return [...new Set([...tags.flags, ...(extraction?.flags ?? [])].map((flag) => flag.field).filter(Boolean))];
}

/** The flags behind `unsureFields`, one per field: the field, why it is unsure and the value proposed for it. */
export function unsureFlags(tags: ProcessedTagsModel, extraction?: ProcessedExtractionModel) {
  const flags = new Map<string, { field: string; reason: string; proposed?: string }>();
  for (const flag of [...tags.flags, ...(extraction?.flags ?? [])]) {
    if (flag.field && !flags.has(flag.field))
      flags.set(flag.field, {
        field: flag.field,
        reason: flag.reason,
        ...(flag.proposed ? { proposed: flag.proposed } : {}),
      });
  }
  return [...flags.values()];
}

/** The words that name each field of a tags answer. @internal */
const TagFieldWords: Record<string, string> = {
  subjectType: 'Subject type',
  domains: 'Domains',
  topics: 'Topics',
  /** The service flags the field as `timeframe`; a model names it by the answer's property, `timeframeType`. */
  timeframe: 'Timeframe',
  timeframeType: 'Timeframe',
  about: 'About',
  titleEn: 'English title',
};

/** The flags of a tags answer, each with the words that name its field. */
export function tagFlagLabel(field: string) {
  return TagFieldWords[field] ?? field;
}

/** The class of a certainty's pill: a date the post states reads calm, an estimate or a conflict warns. */
export function certaintyTone(certainty?: string): InertPillVariant {
  if (certainty === DateCertaintyType.Estimated || certainty === RentalTermStatus.Conflict)
    return InertPillVariant.Warning;
  if (certainty === DateCertaintyType.Stated || certainty === RentalTermStatus.Present) return InertPillVariant.Success;
  return InertPillVariant.Neutral;
}
