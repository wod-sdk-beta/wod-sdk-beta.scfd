import { describe, expect, it } from 'vitest';
import { EnglishTexts } from '../src/admin/scfdConsole/texts/EnglishTexts';
import { RussianTexts } from '../src/admin/scfdConsole/texts/RussianTexts';
import { UzbekTexts } from '../src/admin/scfdConsole/texts/UzbekTexts';
import { brokenTexts, textsOf, untranslated } from './TextRules';

/** Texts that rightly read the same as in English, by their path: codes, names and symbols. */
const SameAsEnglish = new Set([
  // sources
  'sources.platforms.telegram',
  'sources.platforms.instagram',
  // settings
  // posts
  'posts.kinds.post',
  'posts.list.columns.post',
  'posts.post.label',
  // processing
  'processing.answer.dollars',
  'processing.card.unsureField',
  'processing.extraction.area',
  'processing.extraction.quoted',
  'processing.passes.prompt',
  // subjects
  'subjects.monthOfYear',
  'subjects.yearAlone',
  'subjects.listing.squareMetre',
  'subjects.listing.features.internet',
  'subjects.listing.propertyTypes.villa',
  'subjects.event.formats.festival',
  // runs
  'runs.figures.model',
  // pipelines
  'pipelines.discoveries.post',
  'pipelines.canvas.details.model',
  'pipelines.elapsed.milliseconds',
  'pipelines.canvas.nextDue',
  'pipelines.canvas.flow.stateOf',
  // schedules
  'schedules.stage.model',
  // the rest
  'subscribers.nameExample',
  'sdk.FilterSummary.compactMatch',
  'sdk.ToastHost.notificationsHotkey',
  'sdk.ToggleGroupItem.countedName',
]);

const english = textsOf(EnglishTexts);
const russian = textsOf(RussianTexts);
const uzbek = textsOf(UzbekTexts);

describe('the console texts', () => {
  it('hold no empty text and render every value', () => {
    expect([english, russian, uzbek].flatMap(brokenTexts)).toEqual([]);
  });

  it('are translated in full', () => {
    expect(untranslated('ru', russian, english, SameAsEnglish)).toEqual([]);
    expect(untranslated('uz', uzbek, english, SameAsEnglish)).toEqual([]);
  });
});
