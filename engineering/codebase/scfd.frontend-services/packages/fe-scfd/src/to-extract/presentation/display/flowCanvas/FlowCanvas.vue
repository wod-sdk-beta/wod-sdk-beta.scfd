<script setup lang="ts" generic="TNode extends FlowNode">
import {
  computed,
  nextTick,
  onBeforeUnmount,
  onMounted,
  ref,
  shallowRef,
  useAttrs,
  useId,
  useTemplateRef,
  watch,
} from 'vue';
import { cn } from '@wod-sdk-beta/fe/foundation/styles';
import { CanvasArea, type CanvasViewport } from '@wod-sdk-beta/fe/presentation/layout';
import FlowCanvasEdge from './FlowCanvasEdge.vue';
import { DefaultFlowCanvasLabels, type FlowCanvasLabels } from './FlowCanvasLabels';
import FlowCanvasNode from './FlowCanvasNode.vue';
import { FlowDirection, FlowMetrics, flowNeighbour, layoutFlow } from './FlowLayout';
import type { FlowEdge, FlowLane, FlowNode } from './FlowLayout';
import { FlowNodeState } from './FlowNodeState';

/** A flow of nodes in lanes on a plane that pans and zooms, followed with the pointer or the keyboard. */
defineOptions({ name: 'FlowCanvas', inheritAttrs: false });

const props = withDefaults(
  defineProps<{
    lanes: readonly FlowLane[];
    nodes: readonly TNode[];
    edges: readonly FlowEdge[];
    /** The accessible name of the flow. */
    label: string;
    /** The zoom the flow never opens below; a larger flow then opens at its start. */
    minOpenZoom?: number;
    /** The node a flow too large to be shown whole opens at, unless a node is selected. */
    startId?: string | undefined;
    labels?: Partial<FlowCanvasLabels>;
  }>(),
  { minOpenZoom: 0.7, startId: undefined, labels: undefined },
);
/** The id of the node whose details are open. */
const selectedId = defineModel<string | undefined>('selectedId');

defineSlots<{
  /** A node's icon. */
  icon?(props: { node: TNode }): unknown;
  /** The head of a lane; the lane's label when absent. */
  lane?(props: { lane: FlowLane }): unknown;
  /** Replaces a node's figures. */
  'node-badge'?(props: { node: TNode }): unknown;
}>();

/** The gap kept around a flow shown whole (pixels). @internal */
const FitPadding = 16;

/** The smallest zoom, unless the whole flow needs a smaller one. @internal */
const MinZoom = 0.25;

/** The space kept between a revealed part and the area's edge (pixels). @internal */
const RevealGap = 24;

/** Farther than any plane reaches, so a move by it stops at the plane's start (pixels). @internal */
const FarAway = 1e6;

/** The smallest difference between two zooms that is seen. @internal */
const ZoomStep = 0.001;

/** The states whose arrival is announced. @internal */
const SpokenStates: readonly FlowNodeState[] = [
  FlowNodeState.Running,
  FlowNodeState.Completed,
  FlowNodeState.Failed,
  FlowNodeState.Interrupted,
];

const attrs = useAttrs();
const hintId = useId();
const area = useTemplateRef<InstanceType<typeof CanvasArea>>('area');
const texts = computed(() => ({
  ...DefaultFlowCanvasLabels,
  ...props.labels,
  states: { ...DefaultFlowCanvasLabels.states, ...props.labels?.states },
}));
const layout = computed(() => layoutFlow(props.lanes, props.nodes, props.edges));
const placedNodes = computed(() => layout.value.lanes.flatMap((lane) => lane.nodes.map((entry) => entry.node)));
const isKnown = (id?: string) => !!id && placedNodes.value.some((node) => node.id === id);

/** The node that had the focus last. */
const lastFocused = ref<string>();
const tabStop = computed(
  () => [lastFocused.value, selectedId.value].find((id) => isKnown(id)) ?? placedNodes.value[0]?.id,
);

let isPlacing = false;
/** Whether the user chose what the area shows, so nothing but the user moves it. */
let hasMoved = false;

function rootOf() {
  return area.value?.el ?? undefined;
}

/** The area's size, and the zoom buttons over its bottom: their left and right edge and the height they cover. */
const frame = shallowRef({ width: 0, height: 0, buttonsStart: 0, buttonsEnd: 0, buttonsHeight: 0 });

function measureFrame() {
  const root = rootOf();
  if (!root) return;
  const buttons = root.querySelector<HTMLElement>(':scope > [role="group"]');
  frame.value = {
    width: root.clientWidth,
    height: root.clientHeight,
    buttonsStart: buttons?.offsetLeft ?? 0,
    buttonsEnd: buttons ? buttons.offsetLeft + buttons.offsetWidth : 0,
    buttonsHeight: buttons ? root.clientHeight - buttons.offsetTop : 0,
  };
}

/** The zoom that shows a plane of this size whole, never above 100 %. */
function zoomToShow(width: number, height: number) {
  const { width: areaWidth, height: areaHeight } = frame.value;
  if (!areaWidth || !width || !height) return 1;
  return Math.min(1, (areaWidth - 2 * FitPadding) / width, (areaHeight - 2 * FitPadding) / height);
}

/** The room under the lanes that lets the last one's nodes stand clear of the zoom buttons (pixels at 100 %). */
const roomBelow = computed(() => {
  const { width, height, lanes } = layout.value;
  const { buttonsStart, buttonsEnd, buttonsHeight } = frame.value;
  const zoom = Math.max(props.minOpenZoom, zoomToShow(width, height));
  if ((frame.value.height - height * zoom) / 2 >= buttonsHeight) return 0;
  const start = Math.max(0, (frame.value.width - width * zoom) / 2);
  const isUnder = lanes
    .at(-1)
    ?.nodes.some(
      ({ x }) => start + (x + FlowMetrics.ColumnWidth) * zoom > buttonsStart && start + x * zoom < buttonsEnd,
    );
  return isUnder ? buttonsHeight / zoom : 0;
});
const planeHeight = computed(() => layout.value.height + roomBelow.value);

/** The zoom that shows the whole flow. */
const wholeZoom = computed(() => zoomToShow(layout.value.width, planeHeight.value));

function onViewport(viewport: CanvasViewport) {
  if (isPlacing) return;
  hasMoved = wholeZoom.value < props.minOpenZoom || Math.abs(viewport.zoom - wholeZoom.value) > ZoomStep;
}

/** Shows the whole flow, or its start and the node at work where the whole would be too small to read. */
function place() {
  const canvas = area.value;
  if (!canvas || !rootOf()?.clientWidth) return;
  isPlacing = true;
  if (wholeZoom.value >= props.minOpenZoom) {
    canvas.fit();
  } else {
    canvas.zoomTo(props.minOpenZoom);
    canvas.panBy(FarAway, FarAway);
    void nextTick(() => {
      const busy = placedNodes.value.find((node) => node.state === FlowNodeState.Running);
      const id = [selectedId.value, props.startId].find((candidate) => isKnown(candidate)) ?? busy?.id;
      if (id && !hasMoved) reveal(id);
    });
  }
  isPlacing = false;
}

function elementOf(id: string) {
  const nodes = rootOf()?.querySelectorAll<HTMLElement>('[data-flow-node]') ?? [];
  return [...nodes].find((element) => element.dataset.flowNode === id);
}

/** How far a span must move to lie between two edges; its start wins when it does not fit. @internal */
function shiftInto(start: number, end: number, from: number, to: number) {
  if (start < from + RevealGap) return from + RevealGap - start;
  if (end > to - RevealGap) return Math.max(to - RevealGap - end, from + RevealGap - start);
  return 0;
}

/**
 * Moves the plane until a part of the flow is in view, with the texts of its lane where they fit; a lane that reaches
 * the zoom buttons stands above them.
 */
function show(part?: Element) {
  const box = rootOf()?.getBoundingClientRect();
  if (!box || !part) return;
  const { buttonsStart, buttonsEnd, buttonsHeight } = frame.value;
  const target = part.getBoundingClientRect();
  const right = shiftInto(target.left, target.right, box.left, box.right);
  const nodes = part.closest('[data-flow-lane]')?.querySelectorAll('[data-flow-node]') ?? [];
  const row = [target, ...[...nodes].map((node) => node.getBoundingClientRect())];
  const isUnder = row.some(
    (own) => own.right + right > box.left + buttonsStart && own.left + right < box.left + buttonsEnd,
  );
  const bottom = isUnder ? box.bottom - buttonsHeight : box.bottom;
  const rowBottom = Math.max(...row.map((own) => own.bottom));
  const wasPlacing = isPlacing;
  isPlacing = true;
  area.value?.panBy(right, shiftInto(target.top, rowBottom, box.top, bottom));
  isPlacing = wasPlacing;
}

/** Moves the plane until a node is in view. */
function reveal(id: string) {
  show(elementOf(id));
}

/** Moves the focus to a node and brings it into view. */
function focusNode(id: string) {
  elementOf(id)?.focus({ preventScroll: true });
  // The focus may have moved the plane already, and the next measure must see that.
  void nextTick(() => reveal(id));
}

/** Shows what the keyboard reached: the area clips, so the browser does not scroll to it. */
function onFocusIn(event: FocusEvent) {
  const target = event.target as HTMLElement;
  if (!target.matches(':focus-visible')) return;
  show(target);
  // The browser scrolls the page to where the control stood before the plane moved. A focus that went on keeps its place.
  requestAnimationFrame(() => {
    if (target === document.activeElement) target.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  });
}

function onNodeKeydown(id: string, event: KeyboardEvent) {
  if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
  const direction = Object.values(FlowDirection).find((key) => key === event.key);
  if (!direction) return;
  // An arrow without a neighbour must not pan the plane under the focused node.
  event.preventDefault();
  const neighbour = flowNeighbour(layout.value, id, direction);
  if (neighbour) focusNode(neighbour.id);
}

function onKeydown(event: KeyboardEvent) {
  if (event.key !== 'Escape' || !selectedId.value) return;
  event.preventDefault();
  event.stopPropagation();
  selectedId.value = undefined;
}

/** A press on the bare plane closes the open node. */
function onAreaClick(event: MouseEvent) {
  const target = event.target as Element;
  if (selectedId.value && !target.closest('button, a, [data-flow-lane-head]')) selectedId.value = undefined;
}

const spoken = ref('');
watch(
  () => new Map(props.nodes.map((node) => [node.id, node.state])),
  (_now, before) => {
    const changed = (node: TNode) =>
      before.has(node.id) && before.get(node.id) !== node.state && !!node.state && SpokenStates.includes(node.state);
    const lines = layout.value.lanes.flatMap((lane) => {
      const words = lane.nodes
        .filter((entry) => changed(entry.node))
        .map(({ node }) => texts.value.stateOf(node.label, texts.value.states[node.state!]));
      return words.length ? [`${lane.lane.label}: ${words.join(', ')}.`] : [];
    });
    if (lines.length) spoken.value = lines.join(' ');
  },
);

watch(
  () => placedNodes.value.map((node) => node.id).join('\n'),
  () => {
    if (!hasMoved) void nextTick(place);
  },
);

let observer: ResizeObserver | undefined;
onMounted(() => {
  measureFrame();
  place();
  const root = rootOf();
  if (typeof ResizeObserver === 'undefined' || !root) return;
  // Made after the area's own observer, so the area has its new size when this one asks it to fit.
  observer = new ResizeObserver(() => {
    measureFrame();
    if (!hasMoved) place();
  });
  observer.observe(root);
  if (root.firstElementChild) observer.observe(root.firstElementChild);
});
onBeforeUnmount(() => observer?.disconnect());

const rest = computed(() => {
  const others: Record<string, unknown> = { ...attrs };
  delete others.class;
  return others;
});

defineExpose({ el: computed(rootOf), fit: () => area.value?.fit(), reveal, focusNode });
</script>

<template>
  <div v-bind="rest" :class="cn('relative h-96 min-w-0', attrs.class as string)" @keydown="onKeydown">
    <!--
      `clip` keeps the browser from scrolling the plane itself when a node takes the focus. The plane has no transition:
      where the reader wants less motion the SDK gives every one a length, and a node measured then stands a frame behind.
    -->
    <CanvasArea
      ref="area"
      class="h-full overflow-clip rounded-xl bg-background *:transition-none"
      :fit-padding="FitPadding"
      :min-zoom="Math.min(MinZoom, wholeZoom)"
      :labels="texts"
      v-bind="{ 'aria-label': label, 'aria-describedby': hintId, onClick: onAreaClick }"
      @update:viewport="onViewport"
    >
      <!-- The scroll margin keeps a control the page scrolls to clear of bars fixed to the window's edges. -->
      <div
        class="relative [&_:is(a,button)]:scroll-my-16"
        :style="{ width: `${layout.width}px`, height: `${planeHeight}px` }"
        @focusin="onFocusIn"
      >
        <!-- Part of the plane, so the dots move and scale with it. -->
        <div
          aria-hidden="true"
          class="pointer-events-none absolute -inset-[3000px] bg-[radial-gradient(circle,color-mix(in_srgb,currentColor_20%,transparent)_1.2px,transparent_1.2px)] bg-size-[24px_24px]"
        ></div>
        <div
          v-for="lane in layout.lanes"
          :key="lane.lane.id"
          aria-hidden="true"
          class="pointer-events-none absolute rounded-2xl border border-border bg-card/55"
          :class="{ 'border-dashed bg-card/25': lane.lane.isMuted }"
          :style="{ left: `${lane.x}px`, top: `${lane.y}px`, width: `${lane.width}px`, height: `${lane.height}px` }"
        ></div>
        <svg
          aria-hidden="true"
          class="pointer-events-none absolute inset-0 overflow-visible"
          :width="layout.width"
          :height="layout.height"
        >
          <FlowCanvasEdge v-for="edge in layout.edges" :key="edge.id" :placed="edge" />
        </svg>
        <div
          v-for="lane in layout.lanes"
          :key="lane.lane.id"
          role="group"
          :aria-label="lane.lane.label"
          v-bind="{ 'data-flow-lane': lane.lane.id }"
        >
          <div
            class="absolute flex cursor-auto items-center"
            :style="{
              left: `${lane.x + FlowMetrics.LanePaddingX}px`,
              top: `${lane.y + FlowMetrics.LanePaddingY}px`,
              maxWidth: `${lane.width - 4 * FlowMetrics.LanePaddingX}px`,
              height: `${FlowMetrics.LaneHeadHeight}px`,
            }"
            v-bind="{ 'data-flow-lane-head': '' }"
          >
            <slot name="lane" :lane="lane.lane">
              <span class="truncate text-sm font-semibold">{{ lane.lane.label }}</span>
            </slot>
          </div>
          <FlowCanvasNode
            v-for="entry in lane.nodes"
            :key="entry.node.id"
            :placed="entry"
            :state-label="entry.node.state && texts.states[entry.node.state]"
            :is-selected="entry.node.id === selectedId"
            :is-tab-stop="entry.node.id === tabStop"
            @click="selectedId = entry.node.id"
            @focus="lastFocused = entry.node.id"
            @keydown="onNodeKeydown(entry.node.id, $event)"
          >
            <template v-if="$slots.icon" #icon><slot name="icon" :node="entry.node"></slot></template>
            <template v-if="$slots['node-badge']" #badge><slot name="node-badge" :node="entry.node"></slot></template>
          </FlowCanvasNode>
        </div>
      </div>
    </CanvasArea>
    <p :id="hintId" class="sr-only">{{ texts.hint }}</p>
    <p class="sr-only" role="status">{{ spoken }}</p>
  </div>
</template>
