import { RussianSdkMessages } from '../../../to-extract/foundation/i18n/RussianSdkMessages';
import type { ConsoleTexts } from './EnglishTexts';
import { RussianAccess } from './access/RussianAccess';
import { RussianConnect } from './connect/RussianConnect';
import { RussianDates } from './dates/RussianDates';
import { RussianPipelines } from './pipelines/RussianPipelines';
import { RussianPosts } from './posts/RussianPosts';
import { RussianProcessing } from './processing/RussianProcessing';
import { RussianRuns } from './runs/RussianRuns';
import { RussianSchedules } from './schedules/RussianSchedules';
import { RussianSettings } from './settings/RussianSettings';
import { RussianShared } from './shared/RussianShared';
import { RussianSources } from './sources/RussianSources';
import { RussianSubjects } from './subjects/RussianSubjects';
import { RussianSubscribers } from './subscribers/RussianSubscribers';

/** Contains the console's Russian texts by area, and the Russian words of the SDK components; a chunk of their own. */
export const RussianTexts: ConsoleTexts = {
  access: RussianAccess,
  connect: RussianConnect,
  dates: RussianDates,
  pipelines: RussianPipelines,
  posts: RussianPosts,
  processing: RussianProcessing,
  runs: RussianRuns,
  schedules: RussianSchedules,
  settings: RussianSettings,
  shared: RussianShared,
  sources: RussianSources,
  subjects: RussianSubjects,
  subscribers: RussianSubscribers,
  sdk: RussianSdkMessages,
};
