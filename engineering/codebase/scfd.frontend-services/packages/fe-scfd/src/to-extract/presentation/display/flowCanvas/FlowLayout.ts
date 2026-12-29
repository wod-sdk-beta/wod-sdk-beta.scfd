import type { FlowEdgeState } from './FlowEdgeState';
import type { FlowNodeKind } from './FlowNodeKind';
import type { FlowNodeState } from './FlowNodeState';

/** The sizes of a flow at 100 %, in pixels. */
export const FlowMetrics = {
  /** The side of a node's box. */
  NodeSize: 72,
  /** The distance between two columns; a node's texts stay inside it. */
  ColumnWidth: 136,
  /** The columns every lane has room for, so the head of a short lane fits. */
  MinColumns: 4,
  /** The room under a box for its texts and figures. */
  TextHeight: 84,
  /** The space inside a lane, left and right. */
  LanePaddingX: 16,
  /** The space inside a lane, above its head and under its texts. */
  LanePaddingY: 12,
  /** The height of a lane's head. */
  LaneHeadHeight: 32,
  /** The space between a lane's head and its nodes. */
  HeadGap: 14,
  /** The room under the head of a lane that a routed connector enters. */
  GutterHeight: 34,
  /** The space between two lanes. */
  LaneGap: 14,
  /** The space between a box and a connector's end. */
  PortGap: 6,
  /** The length of a connector's arrow head. */
  ArrowLength: 8,
  /** The radius of a routed connector's corners. */
  CornerRadius: 10,
} as const;

/** One lane of a flow, drawn as a row. */
export interface FlowLane {
  readonly id: string;
  readonly label: string;
  /** Whether the lane is drawn faded, as one that is switched off. */
  readonly isMuted?: boolean;
}

/** One node of a flow. */
export interface FlowNode {
  readonly id: string;
  /** The id of the lane that holds the node. */
  readonly lane: string;
  readonly kind: FlowNodeKind;
  readonly label: string;
  /** One line under the label. */
  readonly detail?: string;
  /** Where the node stands; a trigger or a store may have none. */
  readonly state?: FlowNodeState;
  /** The figures under the texts, such as a duration. */
  readonly badge?: string;
  /** The figures as a screen reader says them; the badge when absent. */
  readonly badgeLabel?: string;
  /** The place among the nodes without a column; the given order decides between equals. */
  readonly order?: number;
  /** The column, from 0; the next free one when it is taken. */
  readonly column?: number;
  /** Whether the node is drawn faded, as one that is switched off. */
  readonly isMuted?: boolean;
}

/** One connector of a flow. */
export interface FlowEdge {
  readonly from: string;
  readonly to: string;
  readonly state: FlowEdgeState;
}

/** A point on the plane, in pixels at 100 %. */
export interface FlowPoint {
  readonly x: number;
  readonly y: number;
}

/** A node with its place: the left edge of its column and the top of its box. */
export interface PlacedFlowNode<TNode extends FlowNode = FlowNode> extends FlowPoint {
  readonly node: TNode;
  readonly column: number;
}

/** A lane with its place and its nodes in column order. */
export interface PlacedFlowLane<TNode extends FlowNode = FlowNode> extends FlowPoint {
  readonly lane: FlowLane;
  readonly width: number;
  readonly height: number;
  readonly nodes: readonly PlacedFlowNode<TNode>[];
}

/** A connector with its corners, from the source's side to the target's. */
export interface PlacedFlowEdge {
  readonly id: string;
  readonly edge: FlowEdge;
  readonly points: readonly FlowPoint[];
}

/** A flow with a place for every part. */
export interface FlowLayout<TNode extends FlowNode = FlowNode> {
  readonly width: number;
  readonly height: number;
  readonly lanes: readonly PlacedFlowLane<TNode>[];
  readonly edges: readonly PlacedFlowEdge[];
}

/** Gives every node of one lane a column of its own, then sorts them by it. @internal */
function columnsOf<TNode extends FlowNode>(nodes: readonly TNode[]) {
  const taken = new Set<number>();
  const firstFree = (from: number) => {
    let column = from;
    while (taken.has(column)) column += 1;
    taken.add(column);
    return column;
  };
  const fixed = nodes.filter((node) => node.column !== undefined);
  const flowing = nodes.filter((node) => node.column === undefined).sort((a, b) => (a.order ?? 0) - (b.order ?? 0));
  const placed = fixed.map((node) => ({ node, column: firstFree(Math.max(0, Math.trunc(node.column!))) }));
  let next = 0;
  for (const node of flowing) {
    const column = firstFree(next);
    next = column + 1;
    placed.push({ node, column });
  }
  return placed.sort((a, b) => a.column - b.column);
}

/** Whether a connector runs straight: to the right in one lane, with no node between its ends. @internal */
function isStraight(from: PlacedFlowNode, to: PlacedFlowNode, nodes: readonly PlacedFlowNode[]) {
  if (from.node.lane !== to.node.lane || to.column <= from.column) return false;
  return !nodes.some(({ column }) => column > from.column && column < to.column);
}

/** Places lanes as rows and nodes as columns, and draws the connectors between them; unknown ends are left out. */
export function layoutFlow<TNode extends FlowNode>(
  lanes: readonly FlowLane[],
  nodes: readonly TNode[],
  edges: readonly FlowEdge[],
): FlowLayout<TNode> {
  const M = FlowMetrics;
  const rows = lanes.map((lane) => ({ lane, nodes: columnsOf(nodes.filter((node) => node.lane === lane.id)) }));
  const flat = new Map<string, PlacedFlowNode<TNode>>();
  for (const row of rows) for (const entry of row.nodes) flat.set(entry.node.id, { ...entry, x: 0, y: 0 });
  const inLane = (id: string) => rows.find((row) => row.lane.id === id)?.nodes.map((e) => flat.get(e.node.id)!) ?? [];
  const known = edges.flatMap((edge) => {
    const from = flat.get(edge.from);
    const to = flat.get(edge.to);
    if (!from || !to || from === to) return [];
    return [{ edge, isRouted: !isStraight(from, to, inLane(from.node.lane)) }];
  });
  const entered = new Set(known.filter((entry) => entry.isRouted).map(({ edge }) => flat.get(edge.to)!.node.lane));

  const columns = Math.max(M.MinColumns, ...[...flat.values()].map((entry) => entry.column + 1));
  const width = columns * M.ColumnWidth + 2 * M.LanePaddingX;
  let y = 0;
  const placedLanes = rows.map((row): PlacedFlowLane<TNode> => {
    const gap = entered.has(row.lane.id) ? M.GutterHeight : M.HeadGap;
    const top = y + M.LanePaddingY + M.LaneHeadHeight + gap;
    const height = top - y + M.NodeSize + M.TextHeight + M.LanePaddingY;
    const placed = row.nodes.map((entry) => ({
      ...entry,
      x: M.LanePaddingX + entry.column * M.ColumnWidth,
      y: top,
    }));
    for (const entry of placed) flat.set(entry.node.id, entry);
    const lane = { lane: row.lane, x: 0, y, width, height, nodes: placed };
    y += height + M.LaneGap;
    return lane;
  });

  const half = M.NodeSize / 2;
  const placedEdges = known.map(({ edge, isRouted }): PlacedFlowEdge => {
    const from = flat.get(edge.from)!;
    const to = flat.get(edge.to)!;
    const middle = M.ColumnWidth / 2;
    const start = { x: from.x + middle + half + M.PortGap, y: from.y + half };
    const id = `${edge.from}>${edge.to}`;
    if (!isRouted) {
      return { id, edge, points: [start, { x: to.x + middle - half - M.PortGap, y: to.y + half }] };
    }
    // Out between two columns, along the room under the target lane's head, down into the target.
    const side = from.x + M.ColumnWidth;
    const gutter = to.y - M.GutterHeight / 2 - M.PortGap;
    const end = { x: to.x + middle, y: to.y - M.PortGap };
    return {
      id,
      edge,
      points: [start, { x: side, y: start.y }, { x: side, y: gutter }, { x: end.x, y: gutter }, end],
    };
  });

  return { width, height: Math.max(0, y - M.LaneGap), lanes: placedLanes, edges: placedEdges };
}

/** The SVG path through a connector's points, with round corners, that ends where its arrow head begins. */
export function flowEdgePath(points: readonly FlowPoint[]): string {
  const [first, ...others] = points;
  if (!first || !others.length) return '';
  const last = others.at(-1)!;
  const before = points.at(-2)!;
  const length = Math.hypot(last.x - before.x, last.y - before.y) || 1;
  const cut = Math.min(FlowMetrics.ArrowLength, length) / length;
  const stop = { x: last.x - (last.x - before.x) * cut, y: last.y - (last.y - before.y) * cut };
  const line = [first, ...others.slice(0, -1), stop];
  const parts = [`M${first.x} ${first.y}`];
  for (let index = 1; index < line.length; index += 1) {
    const corner = line[index]!;
    const next = line[index + 1];
    if (!next) {
      parts.push(`L${corner.x} ${corner.y}`);
      continue;
    }
    const into = towards(corner, line[index - 1]!);
    const out = towards(corner, next);
    parts.push(`L${into.x} ${into.y}`, `Q${corner.x} ${corner.y} ${out.x} ${out.y}`);
  }
  return parts.join(' ');
}

/** The point where a corner's curve meets the segment to `end`. @internal */
function towards(corner: FlowPoint, end: FlowPoint): FlowPoint {
  const length = Math.hypot(end.x - corner.x, end.y - corner.y);
  if (!length) return corner;
  const share = Math.min(FlowMetrics.CornerRadius, length / 2) / length;
  return { x: corner.x + (end.x - corner.x) * share, y: corner.y + (end.y - corner.y) * share };
}

/** Defines the ways the keyboard moves through a flow; each value is the key's own name. */
export const FlowDirection = {
  /** Refers to the way back along the flow. */
  Left: 'ArrowLeft',
  /** Refers to the way on along the flow. */
  Right: 'ArrowRight',
  /** Refers to the lane above. */
  Up: 'ArrowUp',
  /** Refers to the lane below. */
  Down: 'ArrowDown',
} as const;

export type FlowDirection = (typeof FlowDirection)[keyof typeof FlowDirection];

/** The node an arrow key moves to: along a connector, else the next in the lane, or the nearest in another lane. */
export function flowNeighbour<TNode extends FlowNode>(
  layout: FlowLayout<TNode>,
  id: string,
  direction: FlowDirection,
): TNode | undefined {
  const row = layout.lanes.findIndex((lane) => lane.nodes.some((entry) => entry.node.id === id));
  const lane = layout.lanes[row];
  if (!lane) return undefined;
  const index = lane.nodes.findIndex((entry) => entry.node.id === id);
  if (direction === FlowDirection.Up || direction === FlowDirection.Down) {
    const others = direction === FlowDirection.Up ? layout.lanes.slice(0, row).reverse() : layout.lanes.slice(row + 1);
    const column = lane.nodes[index]!.column;
    const away = (entry: PlacedFlowNode) => Math.abs(entry.column - column);
    const target = others.find((other) => other.nodes.length);
    return target && [...target.nodes].sort((a, b) => away(a) - away(b))[0]?.node;
  }
  const isForward = direction === FlowDirection.Right;
  const ends = layout.edges
    .filter(({ edge }) => (isForward ? edge.from : edge.to) === id)
    .map(({ edge }) => (isForward ? edge.to : edge.from));
  const near = lane.nodes.find((entry, at) => ends.includes(entry.node.id) && (isForward ? at > index : at < index));
  const beside = lane.nodes[index + (isForward ? 1 : -1)];
  if (near || beside) return (near ?? beside)!.node;
  return layout.lanes.flatMap((other) => other.nodes).find((entry) => ends.includes(entry.node.id))?.node;
}
