import { mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { h, nextTick } from 'vue';
import {
  FlowCanvas,
  FlowEdgeState,
  FlowNodeKind,
  FlowNodeState,
  type FlowNode,
} from '../src/to-extract/presentation/display/flowCanvas';

const lanes = [
  { id: 'a', label: 'Gather' },
  { id: 'b', label: 'Sort' },
];
const nodes: FlowNode[] = [
  { id: 'clock', lane: 'a', kind: FlowNodeKind.Trigger, label: 'Every hour', detail: 'next 12:00' },
  {
    id: 'read',
    lane: 'a',
    kind: FlowNodeKind.Step,
    label: 'Read',
    state: FlowNodeState.Completed,
    badge: '1.2 s · 4 → 3',
    badgeLabel: '1.2 seconds, 4 in, 3 out',
  },
  { id: 'store', lane: 'a', kind: FlowNodeKind.Store, label: '3 queued' },
  { id: 'sort', lane: 'b', kind: FlowNodeKind.Step, label: 'Sort', state: FlowNodeState.Pending },
];
const edges = [
  { from: 'clock', to: 'read', state: FlowEdgeState.Done },
  { from: 'read', to: 'store', state: FlowEdgeState.Done },
  { from: 'store', to: 'sort', state: FlowEdgeState.Running },
];

let wrapper: VueWrapper | undefined;
afterEach(() => {
  wrapper?.unmount();
  vi.unstubAllGlobals();
});

function mountCanvas(props: Record<string, unknown> = {}, slots = {}) {
  const mounted = mount(FlowCanvas, {
    props: {
      lanes,
      nodes,
      edges,
      label: 'The flow',
      'onUpdate:selectedId': (selectedId: string | undefined) => mounted.setProps({ selectedId }),
      ...props,
    },
    slots,
    attachTo: document.body,
  });
  wrapper = mounted;
  return mounted;
}

const nodeOf = (canvas: VueWrapper, id: string) => canvas.get<HTMLElement>(`[data-flow-node="${id}"]`);
const selectedIds = (canvas: VueWrapper) =>
  canvas.findAll('[aria-pressed="true"]').map((node) => node.attributes('data-flow-node'));

/** The nodes with other states, by id. */
function withStates(states: Record<string, FlowNodeState>) {
  return nodes.map((node) => (states[node.id] ? { ...node, state: states[node.id]! } : node));
}

describe('FlowCanvas', () => {
  it('names every lane and node, with the state and the figures in words, in reading order', () => {
    const canvas = mountCanvas();
    expect(canvas.findAll('[data-flow-lane]').map((lane) => lane.attributes('aria-label'))).toEqual(['Gather', 'Sort']);
    expect(canvas.findAll('[data-flow-node]').map((node) => node.attributes('aria-label'))).toEqual([
      'Every hour, next 12:00',
      'Read, completed, 1.2 seconds, 4 in, 3 out',
      '3 queued',
      'Sort, pending',
    ]);
    expect(canvas.get('[aria-roledescription]').attributes('aria-label')).toBe('The flow');
  });

  it('marks a state with more than its colour', () => {
    const states = Object.values(FlowNodeState).filter((state) => state !== FlowNodeState.Planned);
    const canvas = mountCanvas({
      lanes: [lanes[0]],
      nodes: states.map((state) => ({ id: state, lane: 'a', kind: FlowNodeKind.Step, label: 'Step', state })),
      edges: [],
    });
    const marks = states.map((state) =>
      nodeOf(canvas, state)
        .get('svg')
        .html()
        .replace(/class="[^"]*"/, ''),
    );
    expect(new Set(marks).size).toBe(states.length);
  });

  it('lets long figures go on in a second line, broken only between two of them', () => {
    const figures = nodeOf(mountCanvas(), 'read').findAll('.whitespace-nowrap');
    expect(figures.map((figure) => figure.text())).toEqual(['1.2 s', '4 → 3']);
    expect(figures[0]!.element.parentElement!.textContent).toBe('1.2 s · 4 → 3');
  });

  it('selects a node by a click, clears it with Escape and by a press on the bare plane', async () => {
    const canvas = mountCanvas();
    await nodeOf(canvas, 'read').trigger('click');
    expect(selectedIds(canvas)).toEqual(['read']);
    await nodeOf(canvas, 'read').trigger('keydown', { key: 'Escape' });
    expect(selectedIds(canvas)).toEqual([]);
    await nodeOf(canvas, 'sort').trigger('click');
    await canvas.get('[data-flow-lane-head]').trigger('click');
    expect(selectedIds(canvas)).toEqual(['sort']);
    await canvas.get('[data-canvas-plane]').trigger('click');
    expect(selectedIds(canvas)).toEqual([]);
  });

  it('lets Escape through when no node is open', async () => {
    const outside = vi.fn();
    document.body.addEventListener('keydown', outside);
    const canvas = mountCanvas();
    await nodeOf(canvas, 'read').trigger('keydown', { key: 'Escape' });
    expect(outside).toHaveBeenCalledOnce();
    document.body.removeEventListener('keydown', outside);
  });

  it('has one tab stop, which the arrow keys move along the flow', async () => {
    const canvas = mountCanvas();
    const stops = () =>
      canvas.findAll('[data-flow-node][tabindex="0"]').map((node) => node.attributes('data-flow-node'));
    expect(stops()).toEqual(['clock']);
    nodeOf(canvas, 'clock').element.focus();
    const path: (string | undefined)[] = [];
    for (const key of ['ArrowRight', 'ArrowRight', 'ArrowRight', 'ArrowUp', 'ArrowLeft']) {
      await canvas.get(':focus').trigger('keydown', { key });
      path.push((document.activeElement as HTMLElement).dataset.flowNode);
    }
    expect(path).toEqual(['read', 'store', 'sort', 'clock', 'clock']);
    expect(stops()).toEqual(['clock']);
  });

  it('announces what a change of state brought, once and by lane', async () => {
    const canvas = mountCanvas();
    const status = canvas.get('[role="status"]');
    expect(status.text()).toBe('');
    await canvas.setProps({ nodes: withStates({ sort: FlowNodeState.Running }) });
    await nextTick();
    expect(status.text()).toBe('Sort: Sort running.');
    await canvas.setProps({ nodes: withStates({ sort: FlowNodeState.Failed, read: FlowNodeState.Running }) });
    await nextTick();
    expect(status.text()).toBe('Gather: Read running. Sort: Sort failed.');
  });

  it('joins a node and its state as the labels say', async () => {
    const canvas = mountCanvas({ labels: { stateOf: (label: string, state: string) => `${label} — ${state}` } });
    await canvas.setProps({ nodes: withStates({ sort: FlowNodeState.Running }) });
    await nextTick();
    expect(canvas.get('[role="status"]').text()).toBe('Sort: Sort — running.');
  });

  it('says nothing about a node that is new or only waits', async () => {
    const canvas = mountCanvas();
    const added = { id: 'new', lane: 'b', kind: FlowNodeKind.Step, label: 'New', state: FlowNodeState.Running };
    await canvas.setProps({ nodes: [...withStates({ read: FlowNodeState.Pending }), added] });
    await nextTick();
    expect(canvas.get('[role="status"]').text()).toBe('');
  });

  it('draws a caller’s icon, lane head and figures', () => {
    const canvas = mountCanvas(
      {},
      {
        icon: ({ node }: { node: FlowNode }) => h('i', { 'data-icon': node.id }),
        lane: ({ lane }: { lane: { label: string } }) => h('a', { href: '#' }, `Open ${lane.label}`),
        'node-badge': ({ node }: { node: FlowNode }) => h('b', { 'data-figures': node.id }),
      },
    );
    expect(nodeOf(canvas, 'read').find('[data-icon="read"]').exists()).toBe(true);
    expect(nodeOf(canvas, 'read').find('[data-figures="read"]').exists()).toBe(true);
    expect(canvas.findAll('[data-flow-lane-head] a').map((link) => link.text())).toEqual(['Open Gather', 'Open Sort']);
  });

  it('opens at the node it is told to when the flow is too large, unless another is selected', async () => {
    /** Where the nodes of the second lane stand, below the 400 pixels in sight; every other box is in sight. */
    const boxes: Record<string, DOMRect> = { sort: new DOMRect(0, 700, 100, 100), file: new DOMRect(0, 700, 100, 100) };
    const sizes = [
      vi.spyOn(HTMLElement.prototype, 'clientWidth', 'get').mockReturnValue(300),
      vi.spyOn(HTMLElement.prototype, 'clientHeight', 'get').mockReturnValue(400),
      // The zoom buttons stand in the last 40 of them.
      vi.spyOn(HTMLElement.prototype, 'offsetTop', 'get').mockReturnValue(360),
      vi.spyOn(HTMLElement.prototype, 'offsetWidth', 'get').mockReturnValue(1200),
      vi.spyOn(HTMLElement.prototype, 'offsetHeight', 'get').mockReturnValue(3000),
      vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
        return boxes[this.dataset.flowNode ?? ''] ?? new DOMRect(0, 0, 300, 400);
      }),
    ];
    const placeOf = async (props: Record<string, unknown>) => {
      const file = { id: 'file', lane: 'b', kind: FlowNodeKind.Step, label: 'File' };
      const canvas = mountCanvas({ nodes: [...nodes, file], ...props });
      await nextTick();
      await nextTick();
      await nextTick();
      const { transform } = canvas.get<HTMLElement>('[data-canvas-plane]').element.style;
      canvas.unmount();
      return transform;
    };
    const start = await placeOf({});
    const atSort = await placeOf({ startId: 'sort' });
    expect(atSort).not.toBe(start);
    expect(await placeOf({ startId: 'sort', selectedId: 'read' })).toBe(start);
    expect(await placeOf({ startId: 'unknown' })).toBe(start);
    // The texts of the node beside it reach lower, and are brought into sight too.
    boxes.file = new DOMRect(0, 700, 100, 130);
    const heightOf = (transform: string) => Number(/, (-?[\d.]+)px\)/.exec(transform)![1]);
    expect(heightOf(await placeOf({ startId: 'sort' }))).toBe(heightOf(atSort) - 30);
    for (const size of sizes) size.mockRestore();
  });

  it('shows a flow of forty steps whole when asked to', async () => {
    const sizeOf = (key: 'clientWidth' | 'clientHeight' | 'offsetWidth' | 'offsetHeight', plane: string, own: number) =>
      vi.spyOn(HTMLElement.prototype, key, 'get').mockImplementation(function (this: HTMLElement) {
        if (this.dataset.canvasPlane === undefined) return own;
        return parseFloat((this.firstElementChild as HTMLElement).style.getPropertyValue(plane));
      });
    const [width, height] = [844, 254];
    const stubs = [
      sizeOf('clientWidth', 'width', width),
      sizeOf('clientHeight', 'height', height),
      sizeOf('offsetWidth', 'width', width),
      sizeOf('offsetHeight', 'height', height),
    ];
    const canvas = mountCanvas({
      lanes: [lanes[0]],
      nodes: Array.from({ length: 40 }, (_, at) => ({
        id: `step-${at}`,
        lane: 'a',
        kind: FlowNodeKind.Step,
        label: `Step ${at}`,
      })),
      edges: [],
    });
    await nextTick();
    await canvas.get('button[aria-label="Fit to view"]').trigger('click');
    const plane = canvas.get<HTMLElement>('[data-canvas-plane]').element;
    const zoom = Number(/scale\((.+)\)/.exec(plane.style.transform)![1]);
    expect(plane.offsetWidth * zoom).toBeLessThanOrEqual(width);
    for (const stub of stubs) stub.mockRestore();
  });

  it('moves a running connector until it is passed, and none under reduced motion', async () => {
    const cancel = vi.fn();
    const animate = vi.fn(() => ({ cancel }));
    vi.spyOn(window.Element.prototype, 'animate').mockImplementation(animate as never);
    const canvas = mountCanvas();
    await nextTick();
    expect(animate).toHaveBeenCalledOnce();
    await canvas.setProps({ edges: edges.map((edge) => ({ ...edge, state: FlowEdgeState.Done })) });
    await nextTick();
    expect(cancel).toHaveBeenCalledOnce();
    canvas.unmount();

    vi.stubGlobal('matchMedia', (query: string) => ({
      matches: query.includes('prefers-reduced-motion'),
      addEventListener() {},
      removeEventListener() {},
    }));
    mountCanvas();
    await nextTick();
    await nextTick();
    expect(cancel).toHaveBeenCalledTimes(animate.mock.calls.length);
  });

  it('holds a running connector still while it is out of view', async () => {
    const animation = { cancel: vi.fn(), pause: vi.fn(), play: vi.fn() };
    vi.spyOn(window.Element.prototype, 'animate').mockImplementation(() => animation as never);
    let see: (isIntersecting: boolean) => void = () => {};
    const disconnect = vi.fn();
    vi.stubGlobal(
      'IntersectionObserver',
      class {
        constructor(report: (entries: { isIntersecting: boolean }[]) => void) {
          see = (isIntersecting) => report([{ isIntersecting }]);
        }
        observe() {}
        disconnect = disconnect;
      },
    );
    const canvas = mountCanvas();
    await nextTick();
    see(false);
    expect(animation.pause).toHaveBeenCalledOnce();
    see(true);
    expect(animation.play).toHaveBeenCalledOnce();
    canvas.unmount();
    expect(disconnect).toHaveBeenCalledOnce();
  });
});
