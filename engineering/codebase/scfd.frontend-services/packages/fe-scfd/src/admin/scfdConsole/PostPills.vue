<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { computed } from 'vue';
import PillIcon from './PillIcon.vue';
import { useScfdConsole } from './ScfdConsole';
import { kindGlyphOf, readMethodGlyphOf, sectionGlyphOf, Glyph } from './PostGlyphs';
import { PostLabel } from './PostLabels';
import PostLanguagePill from './PostLanguagePill.vue';
import { readMethodOf } from './PostSourceWords';
import { PostSourceFamily } from '../../contracts';
import { UndeterminedLanguage } from './PostSourceSections';

/**
 * Post metadata pills for its source or section, language and removal state. The detail page can also supply a kind.
 * `onImage` draws them in frost for a card's blurred panel; `tone` overrides it, as `tint` for a card's top-start row over
 * the photo. `compact` writes the language as its code. A card keeps
 * its pills on one line; `wrap` lets the detail page's row break instead, so a narrow screen never squeezes the section
 * and source pills down to their padding. A label with no text draws no pill.
 */
defineOptions({ name: 'PostPills' });
const props = withDefaults(
  defineProps<{
    kind?: string;
    pipelineId?: string;
    publisherCategory?: string | null;
    language?: string;
    /** The source's name and family, to add a pill for it. */
    sourceName?: string;
    family?: string;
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
    language: undefined,
    sourceName: undefined,
    family: PostSourceFamily.Site,
    removed: false,
    hidden: undefined,
    onImage: false,
    tone: undefined,
    compact: false,
    wrap: false,
  },
);
const session = useScfdConsole();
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
const postSourceGlyph = computed(() => readMethodGlyphOf(readMethodOf(props.family)));
const tone = computed<InertPillVariant>(
  () => props.tone ?? (props.onImage ? InertPillVariant.Frost : InertPillVariant.Outline),
);
</script>

<template>
  <div
    v-if="kind || category || language || sourceLabel || removed"
    class="flex min-h-6 min-w-0 items-center gap-1.5"
    :class="props.wrap ? 'flex-wrap' : 'flex-nowrap'"
  >
    <InertPill v-if="kind" :variant="tone">
      <template #leading><PillIcon :name="kindGlyphOf(kind)" /></template>
      {{ kind.toLowerCase() }}
    </InertPill>
    <InertPill v-if="category" :variant="tone" is-shrinkable>
      <template #leading>
        <PillIcon :name="props.publisherCategory ? sectionGlyphOf(category) : postSourceGlyph" />
      </template>
      {{ category.toLowerCase() }}
    </InertPill>
    <PostLanguagePill v-if="language" :language="language" :variant="tone" :compact="props.compact" />
    <InertPill v-if="sourceLabel" :variant="tone" is-shrinkable>
      <template #leading><PillIcon :name="postSourceGlyph" /></template>
      {{ sourceLabel.toLowerCase() }}
    </InertPill>
    <InertPill v-if="removed" :variant="tone">
      <template #leading><PillIcon :name="Glyph.Deleted" /></template>
      removed
    </InertPill>
  </div>
</template>
