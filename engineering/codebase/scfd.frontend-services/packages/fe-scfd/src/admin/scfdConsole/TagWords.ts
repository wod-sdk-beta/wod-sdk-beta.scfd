import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import {
  type ProcessedExtractionModel,
  type ProcessedTagsModel,
  DateCertaintyType,
  PostSubjectType,
  RentalTermStatus,
} from '../../contracts';
import { wordsOfCode } from './CodeWords';

import { ProcessingTexts } from './texts/processing/ProcessingTexts';
import { SubjectsTexts } from './texts/subjects/SubjectsTexts';

/** The words of a tags answer's subject type. */
export function subjectTypeWords(type?: PostSubjectType) {
  return type ? wordsOfCode(SubjectsTexts.kinds, type) : ProcessingTexts.noType;
}

/** What the model or the checks were unsure of, one per field: the field, why, and the value proposed for it. */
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

/** The flags of a tags answer, each with the words that name its field. */
export function tagFlagLabel(field: string) {
  const fields: Readonly<Record<string, string>> = ProcessingTexts.tagFields;
  return fields[field] ?? field;
}

/** How a date or a rental term is known, in words. */
export function certaintyWords(certainty: string) {
  return wordsOfCode(SubjectsTexts.event.certainties, certainty);
}

/** The class of a certainty's pill: a date the post states reads calm, an estimate or a conflict warns. */
export function certaintyTone(certainty?: string): InertPillVariant {
  if (certainty === DateCertaintyType.Estimated || certainty === RentalTermStatus.Conflict)
    return InertPillVariant.Warning;
  if (certainty === DateCertaintyType.Stated || certainty === RentalTermStatus.Present) return InertPillVariant.Success;
  return InertPillVariant.Neutral;
}
