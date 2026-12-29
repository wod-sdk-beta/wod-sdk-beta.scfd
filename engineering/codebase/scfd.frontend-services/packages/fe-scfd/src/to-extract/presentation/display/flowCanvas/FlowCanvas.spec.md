# FlowCanvas

A flow of nodes in lanes on a plane that pans and zooms, with live states. Built on the SDK's `CanvasArea`, which stays
the only viewport. Its place among the staged pieces: [presentation.md](../../presentation.md).

Source: [FlowCanvas.vue](FlowCanvas.vue); the layout and the arrow keys are pure functions in
[FlowLayout.ts](FlowLayout.ts).

## Input

| Prop          | Meaning                                                                                          |
| ------------- | ------------------------------------------------------------------------------------------------ |
| `lanes`       | the rows, in order: `{ id, label, isMuted? }`                                                    |
| `nodes`       | `{ id, lane, kind, label, detail?, state?, badge?, badgeLabel?, order?, column?, isMuted? }`     |
| `edges`       | `{ from, to, state }`; `flowEdgeStateOf(from, to)` gives the usual state from the two nodes'     |
| `label`       | the accessible name of the flow                                                                  |
| `selectedId`  | `v-model`: the node whose details are open                                                       |
| `minOpenZoom` | the zoom the flow never opens below, 0.7: at that zoom a phone on its side still reads the texts |
| `startId`     | the node a flow too large to be shown whole opens at, unless a node is selected                  |
| `labels`      | every other text, with English defaults                                                          |

A caller never gives pixels. A node takes its `column` when that is free, else the next free one; nodes without a column
fill the free columns by `order`, then as given. The height comes from the caller's class; it is `h-96` without one.

## Slots

| Slot         | Props      | Meaning                                                         |
| ------------ | ---------- | --------------------------------------------------------------- |
| `icon`       | `{ node }` | the middle of a node's box; 28 px suits it                      |
| `lane`       | `{ lane }` | the lane's head, 32 px high; it may hold links and buttons      |
| `node-badge` | `{ node }` | replaces the figures; it is inside a button, so it only informs |

The handle has `el`, `fit()`, `reveal(id)` and `focusNode(id)`.

## Look

- Kinds: a step is a card, a trigger a dashed card, a store a disc.
- A badge wider than its column goes on in a second line, broken only at a `·` between two figures.
- States: planned, pending, running, completed, failed, skipped, interrupted. Each but planned has its own mark
  (`FlowNodeMarks`) in the corner beside its ring, so none is told by colour alone. Running and failed glow.
- Connectors: dashed while waiting, moving into a node at work, solid when passed, faded into a skipped node, red into a
  failed one. Between neighbours they are straight; any other runs out between two columns and enters its target from
  above, under the head of the target's lane. Two routed connectors into one lane share that room.
- The dots are part of the plane, so they move and scale with it.
- A lane is at least four columns wide, so the head of a short one fits.
- A label takes up to two lines over its figures, and three where a node has none.
- Colours are theme tokens. Under `prefers-reduced-motion` nothing moves; elsewhere a connector out of view holds still
  (`foundation/motion/UseMotionLoop.ts`).

## Viewport

- Opens with the whole flow in view, never above 100 %. Where that would be below `minOpenZoom` it opens at that zoom at
  the flow's start, then moves to the open node, to `startId` or to the node at work.
- Follows a new size and a new set of nodes until the user moves the plane; from then on only the user moves it. The
  "fit" button hands it back and shows any flow whole, however long. A change of state never moves it.
- The plane ends lower where its last lane reaches the zoom buttons, so that lane can stand above them.
- A plain wheel scrolls the page once the plane has nowhere to go; Ctrl, ⌘ and a pinch zoom (`CanvasArea`, `pan`).

## Keyboard and screen reader

- The nodes are one tab stop; the plane, the links and buttons in a lane's head and the zoom buttons are stops of their
  own. Left and Right follow the connectors, then the lane, then cross to another lane; Up and Down go to the nearest
  column of the next lane that has nodes.
- What the keyboard reaches is moved into view, on the plane with the texts of its lane, and on the page.
- Enter, Space and a click open a node; Escape and a press on the bare plane close it. Escape passes on when none is open.
- Every lane is a labelled group, every node a button named by its label, state, detail and figures, in reading order.
- A change to running, completed, failed or interrupted is announced once, politely, by lane. A new node is not. The
  label `stateOf` joins a node and its state, for a language whose words cannot simply follow each other.

## Gaps in `CanvasArea`

- It clips with `overflow: hidden`, which a browser may scroll when a node takes the focus; `overflow-clip` is passed as a
  class here and should be its own default.
- It has no "bring this element into view"; `reveal` measures and calls `panBy`.
- Its zoom buttons lie over the plane, and it does not say what they cover; they are measured here.
- It does not say who moved the plane, so this component tells a user's move from its own by a flag and the zoom.
- `fitViewport` is not exported, so the zoom that shows everything is computed again here.
- It moves without a transition.

## Verification

- [FlowLayout.test.ts](../../../../../tests/FlowLayout.test.ts): columns, lanes, routes, paths, arrow keys, edge states.
- [FlowCanvas.test.ts](../../../../../tests/FlowCanvas.test.ts): names, marks, selection, keys, announcements, slots, motion.
- By hand in Chromium and WebKit: the wheel, zoom, refit, a kept viewport, the focus in view, a drag from a node.
- Not yet verified: a real finger's pinch, a screen reader, a right-to-left page.
