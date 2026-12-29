<script setup lang="ts">
import { computed } from 'vue';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import type { LucideIcon } from 'lucide-vue-next';
import { FlowMetrics, type PlacedFlowNode } from './FlowLayout';
import { FlowNodeKind } from './FlowNodeKind';
import { FlowNodeMarks } from './FlowNodeMarks';
import { FlowNodeState } from './FlowNodeState';

/** One node of a flow as a button: its box with a state ring and mark, then its texts and figures. */
defineOptions({ name: 'FlowCanvasNode' });

const props = defineProps<{
  placed: PlacedFlowNode;
  /** The state in words, when the node has one. */
  stateLabel?: string;
  isSelected: boolean;
  /** Whether this node is the flow's one tab stop. */
  isTabStop: boolean;
}>();

defineSlots<{
  /** The node's icon, drawn in the middle of its box. */
  icon?(): unknown;
  /** Replaces the figures under the texts. */
  badge?(): unknown;
}>();

/** A state's ring, glow and mark; a mark says the state without its colour. */
interface StateLook {
  readonly ring: string;
  readonly glow?: string;
  readonly mark?: LucideIcon;
  readonly tone?: string;
}

/** The light around a box that asks for attention, in the box's own tone. @internal */
const Glow = 'shadow-[0_0_20px_3px_color-mix(in_srgb,currentColor_32%,transparent)]';

const Looks: Record<FlowNodeState, StateLook> = {
  [FlowNodeState.Planned]: { ring: 'ring-1 ring-border-strong' },
  [FlowNodeState.Pending]: {
    ring: 'ring-1 ring-border-strong',
    mark: FlowNodeMarks.pending,
    tone: 'text-muted-foreground',
  },
  [FlowNodeState.Running]: {
    ring: 'ring-2 ring-info',
    glow: `${Glow} text-info motion-safe:animate-pulse`,
    mark: FlowNodeMarks.running,
    tone: 'text-info motion-safe:animate-spin',
  },
  [FlowNodeState.Completed]: { ring: 'ring-2 ring-success/70', mark: FlowNodeMarks.completed, tone: 'text-success' },
  [FlowNodeState.Failed]: {
    ring: 'ring-2 ring-destructive',
    glow: `${Glow} text-destructive`,
    mark: FlowNodeMarks.failed,
    tone: 'text-destructive',
  },
  [FlowNodeState.Skipped]: {
    ring: 'ring-1 ring-border-strong',
    mark: FlowNodeMarks.skipped,
    tone: 'text-muted-foreground',
  },
  [FlowNodeState.Interrupted]: { ring: 'ring-2 ring-warning', mark: FlowNodeMarks.interrupted, tone: 'text-warning' },
};

/** The box of each kind: a card, a dashed card for what starts a lane, a disc for what waits. @internal */
const Shapes: Record<FlowNodeKind, string> = {
  [FlowNodeKind.Step]: 'rounded-2xl bg-card',
  [FlowNodeKind.Trigger]: 'rounded-2xl border-2 border-dashed border-primary/55 bg-primary/8 text-primary',
  [FlowNodeKind.Store]: 'rounded-full bg-muted text-foreground',
};

/** What stands between two figures of a badge, the one place where a long badge may break. @internal */
const FigureSeparator = ' · ';

const node = computed(() => props.placed.node);
const figures = computed(() => node.value.badge?.split(FigureSeparator) ?? []);
const look = computed<StateLook>(() => {
  if (node.value.state) return Looks[node.value.state];
  return { ring: node.value.kind === FlowNodeKind.Store ? 'ring-2 ring-border-strong' : '' };
});
const shape = computed(() => {
  if (node.value.kind === FlowNodeKind.Trigger && node.value.isMuted) {
    return 'rounded-2xl border-2 border-dashed border-border-strong bg-muted/50 text-muted-foreground';
  }
  return Shapes[node.value.kind];
});
const isFaded = computed(() => node.value.isMuted || node.value.state === FlowNodeState.Skipped);
const labelTone = computed(() => {
  if (node.value.state === FlowNodeState.Failed) return 'text-destructive';
  if (props.isSelected) return 'text-primary';
  return isFaded.value ? 'text-muted-foreground' : '';
});
const badgeTone = computed(() => {
  if (node.value.state === FlowNodeState.Failed) return 'bg-destructive/12 text-foreground';
  if (node.value.state === FlowNodeState.Running) return 'bg-info/12 text-foreground';
  return node.value.state === FlowNodeState.Completed
    ? 'bg-success/12 text-foreground'
    : 'bg-muted text-muted-foreground';
});
const spoken = computed(() =>
  [node.value.label, props.stateLabel, node.value.detail, node.value.badgeLabel ?? node.value.badge]
    .filter(Boolean)
    .join(', '),
);
</script>

<template>
  <button
    type="button"
    class="group absolute flex cursor-pointer flex-col items-center px-1.5 text-center focus-visible:outline-hidden"
    :style="{ left: `${placed.x}px`, top: `${placed.y}px`, width: `${FlowMetrics.ColumnWidth}px` }"
    :aria-label="spoken"
    :aria-pressed="isSelected"
    :tabindex="isTabStop ? 0 : -1"
    v-bind="{ 'data-flow-node': node.id, 'data-kind': node.kind, 'data-state': node.state }"
  >
    <span
      class="relative grid shrink-0 place-items-center outline-offset-8 transition-shadow group-focus-visible:outline-2 group-focus-visible:outline-ring"
      :class="[shape, look.ring]"
      :style="{ width: `${FlowMetrics.NodeSize}px`, height: `${FlowMetrics.NodeSize}px` }"
    >
      <span v-if="look.glow" aria-hidden="true" class="absolute inset-0 rounded-[inherit]" :class="look.glow"></span>
      <span
        v-if="isSelected"
        aria-hidden="true"
        class="absolute -inset-1.5 rounded-[inherit] border-2 border-primary"
        v-bind="{ 'data-flow-selection': '' }"
      ></span>
      <span
        class="grid place-items-center motion-safe:transition-transform motion-safe:group-hover:scale-110"
        :class="{ 'opacity-55': isFaded }"
      >
        <slot name="icon"></slot>
      </span>
      <span
        v-if="look.mark"
        class="absolute -top-2 -right-2 grid size-5.5 place-items-center rounded-full bg-card shadow-xs"
      >
        <Icon :icon="look.mark" :size="17" :class="look.tone" />
      </span>
    </span>
    <span
      class="mt-1.5 text-[13px] leading-4 font-semibold wrap-anywhere group-hover:text-primary"
      :class="[labelTone, node.badge ? 'line-clamp-2' : 'line-clamp-3']"
    >
      {{ node.label }}
    </span>
    <span v-if="node.detail" class="mt-0.5 line-clamp-1 w-full text-[11px] leading-4 text-muted-foreground">
      {{ node.detail }}
    </span>
    <slot name="badge">
      <span
        v-if="node.badge"
        class="mt-1 rounded-[9px] px-2 py-px text-[11px] leading-4 font-medium tabular-nums"
        :class="badgeTone"
      >
        <template v-for="(figure, index) in figures" :key="index">
          <template v-if="index">{{ FigureSeparator }}</template>
          <span class="whitespace-nowrap">{{ figure }}</span>
        </template>
      </span>
    </slot>
  </button>
</template>
