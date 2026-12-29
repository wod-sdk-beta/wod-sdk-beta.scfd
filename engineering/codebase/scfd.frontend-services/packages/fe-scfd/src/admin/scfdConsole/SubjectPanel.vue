<script setup lang="ts">
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card, EmptyState, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { type SubjectPostModel, type SubjectTimelineModel, DateCertaintyType, SubjectStatus } from '../../contracts';

import BackLink from './BackLink.vue';
import ConsoleLink from './ConsoleLink.vue';
import PillIcon from './PillIcon.vue';
import { Glyph, kindGlyphOf } from './PostGlyphs';

import {
  cadenceWords,
  subjectKindWords,
  occurrenceDates,
  occurrenceStatusWords,
  occurrenceTone,
  roleTone,
  roleWords,
  subjectStatusWords,
} from './SubjectWords';

import { placeText } from './EventWords';

import { consoleTexts } from './ConsoleLanguage';
import { createLatestRead, createReadSlot } from './ConsoleRead';
import { agoOf, dateOf, dateTimeOf } from './DateWords';
import { useScfdConsole } from './ScfdConsole';
import { useLanguageRead } from './UseLanguageRead';

import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';

import { CoarseHitArea, Padding } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

import { ContentSourceTab } from './ContentSourceTab';

/** One subject: its years with occurrences and posts beside a side column of its cadence, next run and names. */
defineOptions({ name: 'SubjectPanel' });
const props = defineProps<{ subjectId: string }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().subjects);

const PostsPage = 200;
const {
  data: subject,
  state,
  land,
  reset,
} = createReadSlot<SubjectTimelineModel | undefined>(undefined, { canBeMissing: true });
const posts = shallowRef<readonly SubjectPostModel[]>([]);
/** Where the next page of posts starts; none until the first page says there is one. */
const next = ref<string>();
/** Whether the last page of posts asked for could not be read. */
const postsFailed = ref(false);
const appending = ref(false);

/** The subject's own name; the generic word only when the model carries none. */
const title = computed(() => subject.value?.name.trim() || texts.value.unnamed);
const predicted = computed(() =>
  subject.value?.years.flatMap((year) => year.occurrences).find((occurrence) => occurrence.isPredicted),
);
/** The subject's years, newest first; a post stands in every year its occurrence has a day in. */
const years = computed(() => {
  const value = subject.value;
  if (!value) return [];
  const known = new Map(value.years.map((year) => [year.year, year]));
  const all = [...new Set([...known.keys(), ...posts.value.map((post) => post.year)])].sort((a, b) => b - a);
  return all.map((year) => {
    const occurrences = known.get(year)?.occurrences ?? [];
    return {
      year,
      occurrences,
      count: known.get(year)?.posts ?? 0,
      posts: posts.value.filter(
        (post) => post.year === year || occurrences.some((occurrence) => occurrence.id === post.occurrenceId),
      ),
    };
  });
});

/** Reads the first page of posts, or the next one onto those shown. */
const page = createLatestRead(async (signal) => {
  const query = { limit: PostsPage, ...(next.value ? { cursor: next.value } : {}) };
  const result = await session.readSubjectPosts(props.subjectId, query, signal);
  if (signal.aborted) return;
  postsFailed.value = !result.ok;
  if (!result.ok) return;
  posts.value = [...posts.value, ...result.value.data];
  next.value = result.value.hasMore ? result.value.next : undefined;
});
const read = createLatestRead(async (signal) => {
  relabel.cancel();
  reset();
  posts.value = [];
  next.value = undefined;
  postsFailed.value = false;
  session.pageTitle.value = undefined;
  await land(signal, async () => {
    const [timeline] = await Promise.all([session.readSubject(props.subjectId, signal), page.start()]);
    if (timeline.ok && !signal.aborted) session.pageTitle.value = timeline.value.name.trim() || undefined;
    return timeline;
  });
});
/** Reads the subject's labels in the next language; its posts carry none, so they stay as they were loaded. */
const relabel = createLatestRead(async (signal) => {
  if (!subject.value) return;
  const timeline = await session.readSubject(props.subjectId, signal);
  if (signal.aborted) return;
  if (timeline.ok) subject.value = timeline.value;
  else session.reportReadFailure(consoleTexts().shared.notRefreshed(texts.value.read.subject), timeline.failure);
});

async function more() {
  if (appending.value) return;
  appending.value = true;
  await page.start();
  appending.value = false;
}

watch([() => props.subjectId, () => session.client.value], read.start, { immediate: true });
useLanguageRead(relabel.start);
onScopeDispose(() => {
  for (const one of [read, page, relabel]) one.cancel();
  session.pageTitle.value = undefined;
});

function postPlace(post: SubjectPostModel) {
  return post.contentSourceId
    ? ({ kind: PlaceKind.Source, id: post.contentSourceId, tab: ContentSourceTab.Posts, post: post.postId } as const)
    : undefined;
}
</script>

<template>
  <div v-if="subject" class="@container flex min-w-0 flex-col gap-5">
    <BackLink :to="{ kind: PlaceKind.Subjects }" :label="texts.all" />

    <header class="flex min-w-0 flex-wrap items-center gap-2">
      <h1 class="min-w-0 text-2xl font-semibold tracking-tight wrap-anywhere">{{ title }}</h1>
      <InertPill :variant="InertPillVariant.Info">
        <template #leading><PillIcon :name="kindGlyphOf(subject.subjectType)" /></template>
        {{ subjectKindWords(subject.subjectType) }}
      </InertPill>
      <InertPill
        v-if="subject.primaryDomain"
        :variant="InertPillVariant.Outline"
        v-bind="{ title: subject.primaryDomain }"
      >
        {{ subject.primaryDomainLabel }}
      </InertPill>
      <InertPill v-if="subject.status !== SubjectStatus.Active" :variant="InertPillVariant.Warning">
        {{ subjectStatusWords(subject.status) }}
      </InertPill>
      <InertPill v-if="subject.goneAtUtc" :variant="InertPillVariant.Outline" v-bind="{ 'data-subject-gone': '' }">
        <template #leading><PillIcon :name="Glyph.Deleted" /></template>
        {{ consoleTexts().posts.pills.removed }}
        <time :datetime="subject.goneAtUtc" :title="dateTimeOf(subject.goneAtUtc)">
          {{ agoOf(subject.goneAtUtc) }}
        </time>
      </InertPill>
    </header>
    <p v-if="subject.requestedId" class="text-sm text-muted-foreground" role="status">{{ texts.merged }}</p>

    <!-- Wide: the years beside a 22rem side column of facts; narrow: one column, the facts first. -->
    <div class="grid min-w-0 items-start gap-5 @5xl:grid-cols-[minmax(0,1fr)_22rem]">
      <aside :aria-label="texts.factsLabel" class="min-w-0 @5xl:col-start-2 @5xl:row-start-1">
        <Card :padding="Padding.Xl" class="min-w-0">
          <h2 class="text-lg font-semibold">{{ texts.facts }}</h2>
          <dl class="mt-3 grid grid-cols-[repeat(auto-fit,minmax(10rem,1fr))] gap-3 text-sm">
            <div>
              <dt class="text-muted-foreground">{{ texts.cadence }}</dt>
              <dd class="font-semibold">
                {{ cadenceWords(subject.cadenceType) }}
                <span v-if="subject.cadenceConfidence" class="font-normal text-muted-foreground">
                  · {{ texts.sure(Math.round(subject.cadenceConfidence * 100)) }}
                </span>
              </dd>
            </div>
            <div>
              <dt class="text-muted-foreground">{{ texts.nextRun }}</dt>
              <dd class="font-semibold">
                {{ predicted ? `${occurrenceDates(predicted)} · ${texts.predicted}` : '—' }}
              </dd>
            </div>
            <div>
              <dt class="text-muted-foreground">{{ texts.posts }}</dt>
              <dd class="font-semibold">{{ texts.postsFrom(subject.posts, subject.contentSources) }}</dd>
            </div>
            <div>
              <dt class="text-muted-foreground">{{ texts.seen }}</dt>
              <dd class="font-semibold">{{ dateOf(subject.firstSeenAtUtc) }} – {{ dateOf(subject.lastSeenAtUtc) }}</dd>
            </div>
            <div v-if="subject.aliases.length" class="col-span-full">
              <dt class="text-muted-foreground">{{ texts.alsoKnownAs }}</dt>
              <dd class="break-words">{{ subject.aliases.join(' · ') }}</dd>
            </div>
          </dl>
        </Card>
      </aside>

      <div class="@container/main min-w-0 @5xl:col-start-1 @5xl:row-start-1">
        <div class="grid items-start gap-5 @2xl/main:grid-cols-2">
          <ReadFailure
            v-if="postsFailed && !next"
            :what="texts.read.subjectPosts"
            :state="ReadState.Unavailable"
            :retry="page.start"
            class="col-span-full"
            v-bind="{ 'data-posts-failed': '' }"
          />
          <section v-for="row in years" :key="row.year" class="min-w-0" :aria-label="String(row.year)">
            <Card :padding="Padding.Xl" class="grid gap-3">
              <h2 class="flex items-baseline gap-2 text-lg font-semibold">
                {{ row.year }}
                <span class="text-xs font-normal text-muted-foreground">
                  {{ consoleTexts().shared.counts.posts(row.count) }}
                </span>
              </h2>
              <ul v-if="row.occurrences.length" class="grid gap-1.5" :aria-label="texts.occurrences">
                <li
                  v-for="occurrence in row.occurrences"
                  :key="occurrence.id"
                  class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-sm"
                >
                  <span class="font-semibold">{{ occurrence.label }}</span>
                  <span class="tabular-nums">{{ occurrenceDates(occurrence) }}</span>
                  <InertPill :variant="occurrenceTone(occurrence)">
                    {{ occurrenceStatusWords(occurrence) }}
                  </InertPill>
                  <span
                    v-if="occurrence.certaintyType === DateCertaintyType.Estimated && !occurrence.isPredicted"
                    class="text-muted-foreground"
                  >
                    {{ texts.event.certainties.estimated }}
                  </span>
                  <span v-if="occurrence.place" class="text-muted-foreground">
                    {{ placeText(occurrence.place.venue, occurrence.place.city, occurrence.place.country) }}
                  </span>
                </li>
              </ul>
              <ul
                v-if="row.posts.length"
                class="grid gap-1 border-t border-border pt-3 [--coarse-hit-gap-y:8px]"
                :aria-label="texts.posts"
                v-bind="{ 'data-touch-change': 'dense' }"
              >
                <li
                  v-for="post in row.posts"
                  :key="post.postId"
                  class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-sm"
                >
                  <InertPill :variant="roleTone(post.roleType)">{{ roleWords(post) }}</InertPill>
                  <ConsoleLink
                    v-if="postPlace(post)"
                    :to="postPlace(post)!"
                    class="min-w-0 font-medium break-words hover:underline"
                    :class="['relative', CoarseHitArea.After]"
                  >
                    {{ post.title ?? texts.untitledPost }}
                  </ConsoleLink>
                  <span v-else class="min-w-0 font-medium break-words">{{ post.title ?? texts.untitledPost }}</span>
                  <span class="text-muted-foreground">
                    {{ post.contentSource ?? texts.unknownSource }}
                    <template v-if="post.postedAt">· {{ dateOf(post.postedAt) }}</template>
                  </span>
                </li>
              </ul>
              <p v-else-if="!row.occurrences.length" class="text-sm text-muted-foreground">
                {{ texts.nothingThisYear }}
              </p>
            </Card>
          </section>
          <div v-if="next" class="col-span-full flex flex-wrap items-center gap-3">
            <ReadFailure
              v-if="postsFailed"
              :what="texts.read.morePosts"
              :state="ReadState.Unavailable"
              :retry="more"
              v-bind="{ 'data-more-failed': '' }"
            />
            <Button v-else :variant="ButtonVariant.Outline" :is-disabled="appending" @click="more">
              {{ appending ? texts.loadingMore : texts.showMore }}
            </Button>
          </div>
        </div>
      </div>
    </div>
  </div>
  <p v-else-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
    {{ texts.loadingOne }}
  </p>
  <ReadFailure
    v-else-if="state === ReadState.Unavailable"
    :what="texts.read.subject"
    :state="state"
    :retry="read.start"
  />
  <Card v-else :padding="Padding.Sm">
    <EmptyState :title="texts.notFound" :description="texts.notInWorkspace">
      <template #actions>
        <ConsoleLink :to="{ kind: PlaceKind.Subjects }" class="text-sm text-primary hover:underline">
          {{ texts.all }}
        </ConsoleLink>
      </template>
    </EmptyState>
  </Card>
</template>
