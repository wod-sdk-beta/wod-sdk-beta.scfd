<script setup lang="ts">
import { computed, useTemplateRef } from 'vue';
import { useMotionLoop } from '../../../foundation/motion/UseMotionLoop';
import { FlowEdgeState } from './FlowEdgeState';
import { flowEdgePath, FlowMetrics, type PlacedFlowEdge } from './FlowLayout';

/** One connector of a flow: a start dot, a line and an arrow head; the line moves into a node at work. */
defineOptions({ name: 'FlowCanvasEdge' });

const props = defineProps<{ placed: PlacedFlowEdge }>();

/** The dash and the gap of a line nothing has finished passing (pixels). @internal */
const Dash = [6, 5] as const;

/** How long a moving line takes for one dash (ms). @internal */
const DashMs = 550;

/** The radius of the start dot (pixels). @internal */
const DotRadius = 3.5;

const Looks: Record<FlowEdgeState, { tone: string; isDashed: boolean }> = {
  [FlowEdgeState.Waiting]: { tone: 'text-border-strong', isDashed: true },
  [FlowEdgeState.Running]: { tone: 'text-info', isDashed: true },
  [FlowEdgeState.Done]: { tone: 'text-success', isDashed: false },
  [FlowEdgeState.Skipped]: { tone: 'text-border-strong opacity-50', isDashed: true },
  [FlowEdgeState.Failed]: { tone: 'text-destructive', isDashed: false },
};

const line = useTemplateRef<SVGPathElement>('line');
const look = computed(() => Looks[props.placed.edge.state]);
const path = computed(() => flowEdgePath(props.placed.points));
const start = computed(() => props.placed.points[0]!);
const arrow = computed(() => {
  const [before, end] = props.placed.points.slice(-2) as [{ x: number; y: number }, { x: number; y: number }];
  const angle = (Math.atan2(end.y - before.y, end.x - before.x) * 180) / Math.PI;
  return `translate(${end.x} ${end.y}) rotate(${angle})`;
});
const flow = {
  keyframes: [{ strokeDashoffset: Dash[0] + Dash[1] }, { strokeDashoffset: 0 }],
  durationMs: DashMs,
};
useMotionLoop(line, () => (props.placed.edge.state === FlowEdgeState.Running ? flow : undefined));
</script>

<template>
  <g :class="look.tone" v-bind="{ 'data-flow-edge': placed.id, 'data-state': placed.edge.state }">
    <circle :cx="start.x" :cy="start.y" :r="DotRadius" fill="currentColor" />
    <path
      ref="line"
      :d="path"
      fill="none"
      stroke="currentColor"
      stroke-width="2"
      :stroke-dasharray="look.isDashed ? Dash.join(' ') : undefined"
    />
    <path
      :d="`M${-FlowMetrics.ArrowLength} -5 L0 0 L${-FlowMetrics.ArrowLength} 5 Z`"
      :transform="arrow"
      fill="currentColor"
    />
  </g>
</template>
