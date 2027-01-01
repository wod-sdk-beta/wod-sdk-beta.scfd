import { describe, expect, it } from 'vitest';
import { AccessTexts } from '../src/admin/scfdConsole/texts/access/AccessTexts';
import { ConnectTexts } from '../src/admin/scfdConsole/texts/connect/ConnectTexts';
import { DatesTexts } from '../src/admin/scfdConsole/texts/dates/DatesTexts';
import { PipelinesTexts } from '../src/admin/scfdConsole/texts/pipelines/PipelinesTexts';
import { PostsTexts } from '../src/admin/scfdConsole/texts/posts/PostsTexts';
import { ProcessingTexts } from '../src/admin/scfdConsole/texts/processing/ProcessingTexts';
import { RunsTexts } from '../src/admin/scfdConsole/texts/runs/RunsTexts';
import { SchedulesTexts } from '../src/admin/scfdConsole/texts/schedules/SchedulesTexts';
import { SettingsTexts } from '../src/admin/scfdConsole/texts/settings/SettingsTexts';
import { SharedTexts } from '../src/admin/scfdConsole/texts/shared/SharedTexts';
import { SourcesTexts } from '../src/admin/scfdConsole/texts/sources/SourcesTexts';
import { SubjectsTexts } from '../src/admin/scfdConsole/texts/subjects/SubjectsTexts';
import { SubscribersTexts } from '../src/admin/scfdConsole/texts/subscribers/SubscribersTexts';
import { brokenTexts, textsOf } from './TextRules';

/** Every text module of the console, by its folder. */
const ConsoleTexts = {
  access: AccessTexts,
  connect: ConnectTexts,
  dates: DatesTexts,
  pipelines: PipelinesTexts,
  posts: PostsTexts,
  processing: ProcessingTexts,
  runs: RunsTexts,
  schedules: SchedulesTexts,
  settings: SettingsTexts,
  shared: SharedTexts,
  sources: SourcesTexts,
  subjects: SubjectsTexts,
  subscribers: SubscribersTexts,
};

describe('the console texts', () => {
  it('hold no empty text and render every value', () => {
    expect(brokenTexts(textsOf(ConsoleTexts))).toEqual([]);
  });
});
