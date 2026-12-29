import { UzbekSdkMessages } from '../../../to-extract/foundation/i18n/UzbekSdkMessages';
import type { ConsoleTexts } from './EnglishTexts';
import { UzbekAccess } from './access/UzbekAccess';
import { UzbekConnect } from './connect/UzbekConnect';
import { UzbekDates } from './dates/UzbekDates';
import { UzbekPipelines } from './pipelines/UzbekPipelines';
import { UzbekPosts } from './posts/UzbekPosts';
import { UzbekProcessing } from './processing/UzbekProcessing';
import { UzbekRuns } from './runs/UzbekRuns';
import { UzbekSchedules } from './schedules/UzbekSchedules';
import { UzbekSettings } from './settings/UzbekSettings';
import { UzbekShared } from './shared/UzbekShared';
import { UzbekSources } from './sources/UzbekSources';
import { UzbekSubjects } from './subjects/UzbekSubjects';
import { UzbekSubscribers } from './subscribers/UzbekSubscribers';

/** Contains the console's Uzbek texts by area, and the Uzbek words of the SDK components; a chunk of their own. */
export const UzbekTexts: ConsoleTexts = {
  access: UzbekAccess,
  connect: UzbekConnect,
  dates: UzbekDates,
  pipelines: UzbekPipelines,
  posts: UzbekPosts,
  processing: UzbekProcessing,
  runs: UzbekRuns,
  schedules: UzbekSchedules,
  settings: UzbekSettings,
  shared: UzbekShared,
  sources: UzbekSources,
  subjects: UzbekSubjects,
  subscribers: UzbekSubscribers,
  sdk: UzbekSdkMessages,
};
