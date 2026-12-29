import { EnglishAccess } from './access/EnglishAccess';
import { EnglishConnect } from './connect/EnglishConnect';
import { EnglishDates } from './dates/EnglishDates';
import { EnglishPipelines } from './pipelines/EnglishPipelines';
import { EnglishPosts } from './posts/EnglishPosts';
import { EnglishProcessing } from './processing/EnglishProcessing';
import { EnglishRuns } from './runs/EnglishRuns';
import { EnglishSchedules } from './schedules/EnglishSchedules';
import { EnglishSettings } from './settings/EnglishSettings';
import { EnglishShared } from './shared/EnglishShared';
import { EnglishSources } from './sources/EnglishSources';
import { EnglishSubjects } from './subjects/EnglishSubjects';
import { EnglishSubscribers } from './subscribers/EnglishSubscribers';

/** Contains the console's English texts by area; they are the source, so their shape is every language's. */
export const EnglishTexts = {
  access: EnglishAccess,
  connect: EnglishConnect,
  dates: EnglishDates,
  pipelines: EnglishPipelines,
  posts: EnglishPosts,
  processing: EnglishProcessing,
  runs: EnglishRuns,
  schedules: EnglishSchedules,
  settings: EnglishSettings,
  shared: EnglishShared,
  sources: EnglishSources,
  subjects: EnglishSubjects,
  subscribers: EnglishSubscribers,
};

/** The console's texts in one language; the SDK speaks English itself, so English carries no words for it. */
export type ConsoleTexts = typeof EnglishTexts & { readonly sdk?: Readonly<Record<string, string>> };
