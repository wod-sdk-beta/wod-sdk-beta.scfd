<script setup lang="ts">
import { computed } from 'vue';
import type { InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import CollectionPill from './CollectionPill.vue';
import PillIcon from './PillIcon.vue';
import { useScfdConsole } from './ScfdConsole';
import { kindGlyphOf, readMethodGlyphOf, sectionGlyphOf, Glyph } from './PostGlyphs';
import { PostLabel } from './PostLabels';
import PostLanguagePill from './PostLanguagePill.vue';
import { readMethodOf, PillTone } from './SourceWords';
import { SourceFamily } from '../../contracts';
import { UndeterminedLanguage } from './SourceSections';

/** A tone both pills draw: CollectionPill by name, PostLanguagePill as the SDK variant of the same name. */
type SharedTone = PillTone & InertPillVariant;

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
    tone?: SharedTone;
    compact?: boolean;
    wrap?: boolean;
  }>(),
  {
    kind: undefined,
    pipelineId: undefined,
    publisherCategory: undefined,
    language: undefined,
    sourceName: undefined,
    family: SourceFamily.Site,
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
const sourceGlyph = computed(() => readMethodGlyphOf(readMethodOf(props.family)));
const tone = computed<SharedTone>(() => props.tone ?? (props.onImage ? PillTone.Frost : PillTone.Outline));
</script>

<template>
  <div
    v-if="kind || category || language || sourceLabel || removed"
    class="flex min-h-6 min-w-0 items-center gap-1.5"
    :class="props.wrap ? 'flex-wrap' : 'flex-nowrap'"
  >
    <CollectionPill v-if="kind" :tone="tone">
      <template #icon><PillIcon :name="kindGlyphOf(kind)" /></template>
      {{ kind.toLowerCase() }}
    </CollectionPill>
    <CollectionPill v-if="category" :tone="tone" shrinkable>
      <template #icon><PillIcon :name="props.publisherCategory ? sectionGlyphOf(category) : sourceGlyph" /></template>
      {{ category.toLowerCase() }}
    </CollectionPill>
    <PostLanguagePill v-if="language" :language="language" :variant="tone" :compact="props.compact" />
    <CollectionPill v-if="sourceLabel" :tone="tone" shrinkable>
      <template #icon><PillIcon :name="sourceGlyph" /></template>
      {{ sourceLabel.toLowerCase() }}
    </CollectionPill>
    <CollectionPill v-if="removed" :tone="tone">
      <template #icon><PillIcon :name="Glyph.Deleted" /></template>
      removed
    </CollectionPill>
  </div>
</template>
