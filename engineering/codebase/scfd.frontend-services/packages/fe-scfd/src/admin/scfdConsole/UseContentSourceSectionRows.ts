import { computed, toValue, type MaybeRefOrGetter } from 'vue';
import { type PipelineModel, ContentSourceStatus, WorkType } from '../../contracts';
import { useScfdConsole } from './ScfdConsole';
import { sameSection, type ContentSourceSection } from './ContentSourceSections';

/** One section of a source: one the adapter lists, with its pipeline when one collects it, or a pipeline alone. */
export interface SectionRow {
  readonly key: string;
  readonly label: string;
  readonly section?: ContentSourceSection;
  readonly pipeline?: PipelineModel;
}

/** A pipeline's schedule of one kind. */
export function scheduleOf(pipeline: PipelineModel | undefined, kind: typeof WorkType.Capture | typeof WorkType.Check) {
  return pipeline?.schedules.find((row) => row.type === kind);
}

/** Whether the section's capture schedule collects it: it has a pipeline, not paused, its capture on. */
export function isCollected(row: SectionRow) {
  return (
    !!row.pipeline &&
    row.pipeline.status !== ContentSourceStatus.Paused &&
    !!scheduleOf(row.pipeline, 'capture')?.isEnabled
  );
}

/** Whether the section's Post Preview Capture or FollowUp Capture stage is on; those replace the capture schedule. */
export function isCollectedByStages(row: SectionRow) {
  return !!row.pipeline?.schedules.some(
    (schedule) =>
      (schedule.type === WorkType.PostPreviewCapture || schedule.type === WorkType.PostFollowUpCapture) &&
      schedule.stage?.isDisabled !== true,
  );
}

/** Whether the section is collected at all: by its capture schedule, or by its stages while not paused. */
export function isSectionOn(row: SectionRow) {
  return isCollected(row) || (isCollectedByStages(row) && row.pipeline?.status !== ContentSourceStatus.Paused);
}

/** A source's sections as Settings and the Overview list them: each adapter section with its pipeline, then orphans. */
export function useContentSourceSectionRows(contentSourceId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  const pipelines = computed(() =>
    session.pipelines.value.filter((item) => item.contentSourceId === toValue(contentSourceId)),
  );
  const rows = computed<SectionRow[]>(() => {
    const listed = session.sectionsOf(toValue(contentSourceId)).map((section) => ({
      key: section.url,
      label: section.label,
      section,
      pipeline: pipelines.value.find((item) => !!item.scope.url && sameSection(item.scope.url, section.url)),
    }));
    const extra = pipelines.value
      .filter((pipeline) => !listed.some((row) => row.pipeline?.id === pipeline.id))
      .map((pipeline) => ({ key: pipeline.id, label: session.sectionLabel(pipeline.id), pipeline }));
    return [...listed, ...extra];
  });

  function toggle(row: SectionRow, on: boolean): Promise<boolean> {
    if (row.pipeline && isCollectedByStages(row)) return session.setPipelinePaused(row.pipeline.id, !on);
    if (row.section) return session.setSectionCollecting(toValue(contentSourceId), row.section, on);
    if (row.pipeline) return session.setPipelineCollecting(row.pipeline.id, on);
    return Promise.resolve(false);
  }

  return { rows, toggle };
}
