import { describe, expect, it } from 'vitest';
import {
  FlowEdgeState,
  flowEdgeStateOf,
  FlowMetrics,
  FlowNodeKind,
  FlowNodeState,
  layoutFlow,
  type FlowEdge,
  type FlowLane,
  type FlowNode,
} from '../src/to-extract/presentation/display/flowCanvas';
import {
  FlowDirection,
  flowEdgePath,
  flowNeighbour,
} from '../src/to-extract/presentation/display/flowCanvas/FlowLayout';

const lanes: FlowLane[] = [
  { id: 'a', label: 'A' },
  { id: 'b', label: 'B' },
];

function step(id: string, lane = 'a', more: Partial<FlowNode> = {}): FlowNode {
  return { id, lane, kind: FlowNodeKind.Step, label: id, ...more };
}

function edge(from: string, to: string): FlowEdge {
  return { from, to, state: FlowEdgeState.Waiting };
}

/** Each lane's nodes with their columns: `a: x0 y1`. */
function columnsOf(nodes: FlowNode[], rows = lanes) {
  return layoutFlow(rows, nodes, []).lanes.map(
    (lane) => `${lane.lane.id}: ${lane.nodes.map((entry) => `${entry.node.id}${entry.column}`).join(' ')}`,
  );
}

describe('layoutFlow', () => {
  it('keeps the given order in a lane and starts every lane at the first column', () => {
    expect(columnsOf([step('x'), step('p', 'b'), step('y'), step('q', 'b')])).toEqual(['a: x0 y1', 'b: p0 q1']);
  });

  it('sorts by order and leaves the columns that are asked for', () => {
    expect(
      columnsOf([step('x', 'a', { order: 2 }), step('y', 'a', { order: 1 }), step('z', 'a', { column: 1 })]),
    ).toEqual(['a: y0 z1 x2', 'b: ']);
  });

  it('moves a node to the next free column when its own is taken', () => {
    expect(columnsOf([step('x', 'a', { column: 3 }), step('y', 'a', { column: 3 })])[0]).toBe('a: x3 y4');
  });

  it('gives every lane the width of the widest one and stacks them without overlap', () => {
    const { lanes: rows, width, height } = layoutFlow(lanes, [step('x'), step('y'), step('p', 'b')], []);
    expect(rows.map((row) => row.width)).toEqual([width, width]);
    expect(rows[1]!.y).toBe(rows[0]!.height + FlowMetrics.LaneGap);
    expect(height).toBe(rows[1]!.y + rows[1]!.height);
  });

  it('gives a lane with one node or none the width its head needs', () => {
    const least = FlowMetrics.MinColumns * FlowMetrics.ColumnWidth + 2 * FlowMetrics.LanePaddingX;
    expect(layoutFlow(lanes, [step('x')], []).width).toBe(least);
    expect(layoutFlow(lanes, [], []).lanes.map((row) => row.width)).toEqual([least, least]);
  });

  it('draws a connector between neighbours as one straight line between their sides', () => {
    const [line] = layoutFlow(lanes, [step('x'), step('y')], [edge('x', 'y')]).edges;
    const [start, end] = line!.points;
    expect(line!.points).toHaveLength(2);
    expect(start!.y).toBe(end!.y);
    expect(end!.x - start!.x).toBe(FlowMetrics.ColumnWidth - FlowMetrics.NodeSize - 2 * FlowMetrics.PortGap);
  });

  it('leads a connector into another lane under its head and down into the node', () => {
    const { edges, lanes: rows } = layoutFlow(lanes, [step('x'), step('y'), step('p', 'b')], [edge('y', 'p')]);
    const points = edges[0]!.points;
    const target = rows[1]!.nodes[0]!;
    const gutter = points[2]!.y;
    expect(points).toHaveLength(5);
    expect(gutter).toBeGreaterThan(rows[1]!.y + FlowMetrics.LanePaddingY + FlowMetrics.LaneHeadHeight);
    expect(gutter).toBeLessThan(target.y);
    expect(points.at(-1)).toEqual({ x: target.x + FlowMetrics.ColumnWidth / 2, y: target.y - FlowMetrics.PortGap });
  });

  it('leads a connector around the nodes between its ends', () => {
    const { edges } = layoutFlow(lanes, [step('x'), step('y'), step('z')], [edge('x', 'z'), edge('z', 'x')]);
    expect(edges.map((line) => line.points.length)).toEqual([5, 5]);
  });

  it('leaves out a connector whose end is unknown and a node whose lane is', () => {
    const layout = layoutFlow(lanes, [step('x'), step('lost', 'c')], [edge('x', 'lost'), edge('x', 'x')]);
    expect(layout.edges).toEqual([]);
    expect(layout.lanes.flatMap((lane) => lane.nodes)).toHaveLength(1);
  });

  it('is empty without lanes', () => {
    expect(layoutFlow([], [step('x')], [])).toMatchObject({ height: 0, lanes: [], edges: [] });
  });
});

describe('flowEdgePath', () => {
  it('ends where the arrow head begins', () => {
    const path = flowEdgePath([
      { x: 0, y: 5 },
      { x: 60, y: 5 },
    ]);
    expect(path).toBe(`M0 5 L${60 - FlowMetrics.ArrowLength} 5`);
  });

  it('rounds each corner, and by less where a segment is short', () => {
    const path = flowEdgePath([
      { x: 0, y: 0 },
      { x: 100, y: 0 },
      { x: 100, y: 100 },
    ]);
    expect(path).toBe('M0 0 L90 0 Q100 0 100 10 L100 92');
    const short = flowEdgePath([
      { x: 0, y: 0 },
      { x: 8, y: 0 },
      { x: 8, y: 100 },
    ]);
    expect(short).toContain('L4 0 Q8 0');
  });
});

describe('flowNeighbour', () => {
  const nodes = [step('x'), step('y'), step('z'), step('p', 'b'), step('q', 'b')];
  const layout = layoutFlow(lanes, nodes, [edge('x', 'z'), edge('z', 'q')]);
  const move = (id: string, direction: FlowDirection) => flowNeighbour(layout, id, direction)?.id;

  it('follows a connector before the next column', () => {
    expect(move('x', FlowDirection.Right)).toBe('z');
    expect(move('z', FlowDirection.Left)).toBe('x');
  });

  it('takes the next in the lane where no connector leads on, and crosses at the lane’s end', () => {
    expect(move('y', FlowDirection.Right)).toBe('z');
    expect(move('z', FlowDirection.Right)).toBe('q');
  });

  it('goes to the nearest column of another lane, and nowhere past the first or the last', () => {
    expect(move('z', FlowDirection.Down)).toBe('q');
    expect(move('p', FlowDirection.Up)).toBe('x');
    expect(move('x', FlowDirection.Up)).toBeUndefined();
    expect(move('x', FlowDirection.Left)).toBeUndefined();
    expect(move('gone', FlowDirection.Left)).toBeUndefined();
  });

  it('passes over a lane without nodes', () => {
    const rows = [lanes[0]!, { id: 'empty', label: 'Empty' }, lanes[1]!];
    expect(flowNeighbour(layoutFlow(rows, nodes, []), 'x', FlowDirection.Down)?.id).toBe('p');
  });
});

describe('flowEdgeStateOf', () => {
  it.each([
    [FlowNodeState.Completed, FlowNodeState.Running, FlowEdgeState.Running],
    [FlowNodeState.Completed, FlowNodeState.Completed, FlowEdgeState.Done],
    [FlowNodeState.Completed, FlowNodeState.Failed, FlowEdgeState.Failed],
    [FlowNodeState.Failed, FlowNodeState.Skipped, FlowEdgeState.Skipped],
    [FlowNodeState.Running, FlowNodeState.Pending, FlowEdgeState.Waiting],
    [FlowNodeState.Completed, undefined, FlowEdgeState.Done],
    [FlowNodeState.Skipped, undefined, FlowEdgeState.Skipped],
    [undefined, undefined, FlowEdgeState.Waiting],
  ])('from %s to %s is %s', (from, to, state) => {
    expect(flowEdgeStateOf(from, to)).toBe(state);
  });
});
