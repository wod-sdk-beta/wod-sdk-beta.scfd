<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed } from 'vue';
import PillIcon from './PillIcon.vue';
import { useScfdConsole } from './ScfdConsole';
import { kindGlyphOf, readMethodGlyphOf, sectionGlyphOf, Glyph } from './PostGlyphs';
import { PostLabel, postKindWords } from './PostLabels';
import PostLanguagePill from './PostLanguagePill.vue';
import { readMethodOf } from './ContentSourceWords';
import { PlatformInstanceType } from '../../contracts';
import { UndeterminedLanguage } from './ContentSourceSections';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';

/** Post metadata pills for its source or section, language and removal state; a label with no text draws none. */
defineOptions({ name: 'PostPills' });
const props = withDefaults(
  defineProps<{
    kind?: string;
    pipelineId?: string;
    publisherCategory?: string | null;
    /** The publisher category's key, which its glyph is chosen by. */
    publisherCategoryKey?: string;
    language?: string;
    /** The source's name and platform, to add a pill for it. */
    sourceName?: string;
    platformInstanceType?: string;
    removed?: boolean;
    /** Labels to leave out because the list's filter already states them. */
    hidden?: ReadonlySet<PostLabel>;
    onImage?: boolean;
    tone?: InertPillVariant;
    compact?: boolean;
    wrap?: boolean;
  }>(),
  {
    kind: undefined,
    pipelineId: undefined,
    publisherCategory: undefined,
    publisherCategoryKey: undefined,
    language: undefined,
    sourceName: undefined,
    platformInstanceType: PlatformInstanceType.Other,
    removed: false,
    hidden: undefined,
    onImage: false,
    tone: undefined,
    compact: false,
    wrap: false,
  },
);
const session = useScfdConsole();
const texts = computed(() => consoleTexts().posts);
const section = computed(() => (props.pipelineId ? session.sectionParts(props.pipelineId) : undefined));
const shows = (label: PostLabel) => !props.hidden?.has(label);
const kind = computed(() => (shows(PostLabel.Kind) ? props.kind : undefined));
/** A label's text, or nothing for a missing or blank one, so no empty pill is drawn. */
const textOf = (value: string | null | undefined) => value?.trim() || undefined;
const category = computed(() => {
  if (!shows(PostLabel.Section)) return undefined;
  return textOf(props.publisherCategory === undefined ? section.value?.name : props.publisherCategory);
});
const sourceLabel = computed(() => textOf(props.sourceName));
const language = computed(() => {
  const locale = props.language ?? section.value?.locale;
  return shows(PostLabel.Language) && locale !== UndeterminedLanguage ? locale : undefined;
});
const removed = computed(() => props.removed && shows(PostLabel.Removed));
const contentSourceGlyph = computed(() => readMethodGlyphOf(readMethodOf(props.platformInstanceType)));
const tone = computed<InertPillVariant>(
  () => props.tone ?? (props.onImage ? InertPillVariant.Frost : InertPillVariant.Outline),
);
const lowerCased = (text: string) => text.toLocaleLowerCase(consoleLocale());
</script>

<template>
  <div
    v-if="kind || category || language || sourceLabel || removed"
    class="flex min-h-6 min-w-0 items-center gap-1.5"
    :class="props.wrap ? 'flex-wrap' : 'flex-nowrap'"
  >
    <InertPill v-if="kind" :variant="tone">
      <template #leading><PillIcon :name="kindGlyphOf(kind)" /></template>
      {{ postKindWords(kind) }}
    </InertPill>
    <InertPill v-if="category" :variant="tone" is-shrinkable>
      <template #leading>
        <PillIcon
          :name="props.publisherCategory ? sectionGlyphOf(props.publisherCategoryKey ?? '') : contentSourceGlyph"
        />
      </template>
      {{ lowerCased(category) }}
    </InertPill>
    <PostLanguagePill v-if="language" :language="language" :variant="tone" :compact="props.compact" />
    <InertPill v-if="sourceLabel" :variant="tone" is-shrinkable>
      <template #leading><PillIcon :name="contentSourceGlyph" /></template>
      {{ lowerCased(sourceLabel) }}
    </InertPill>
    <InertPill v-if="removed" :variant="tone">
      <template #leading><PillIcon :name="Glyph.Deleted" /></template>
      {{ texts.pills.removed }}
    </InertPill>
  </div>
</template>
