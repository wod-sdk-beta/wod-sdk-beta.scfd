# OrientationGate

Holds a screen back while the device is held a way the screen does not work, shows how to turn it, and offers another way
on. It wraps a component, a page or a whole router view. Its place among the staged pieces:
[presentation.md](../../presentation.md).

Source: [OrientationGate.vue](OrientationGate.vue); `useOrientationGate` is the same decision for a caller that draws its
own gate.

## Input

| Prop         | Meaning                                                              |
| ------------ | -------------------------------------------------------------------- |
| `blocked`    | the orientation the screen does not work in: `portrait`, `landscape` |
| `devices`    | the device classes the gate applies to; phones when absent           |
| `isDisabled` | switches the gate off                                                |
| `labels`     | `title`, `description`, `turn`, `refused`, with English defaults     |

| Slot          | Meaning                                                                                          |
| ------------- | ------------------------------------------------------------------------------------------------ |
| default       | the screen; it stays mounted with its state, hidden and `inert`, while the gate is up            |
| `alternative` | another way on. WCAG 1.3.4 allows a fixed orientation only where it is essential, so give a link |

The wrapper of the screen has `display: contents`, so the screen is laid out as if the gate were not there. A sheet or
dialog the screen teleports to the body is outside it and stays open above the gate.

## The decision

| Case                                         | Answer                                                                            |
| -------------------------------------------- | --------------------------------------------------------------------------------- |
| a narrow desktop window                      | passes: a phone needs a coarse primary pointer                                    |
| a phone on its side, wider than `md`         | a phone: the short side of the whole screen decides, under 600 px                 |
| a tablet or an opened foldable, split or not | not a phone: the whole screen's short side is 600 px or more                      |
| an open keyboard, a window wider than high   | still upright: `screen.orientation` decides                                       |
| iOS before 16.4, without that API            | the media query decides; there an open keyboard can lift the gate until it closes |
| a server, a test page, before the mount      | never blocks                                                                      |

The SDK's `detectDeviceClass` is not used: it takes any window under `md` for a phone, so a narrow desktop window and an
opened foldable held upright (673 px) would be blocked.

`readGateDevice()` gives the same answer about the device once and at once, before the mount, for a caller that picks the
first view by it.

## On a small phone

- The gate comes into view when it goes up: what stands above it can take the whole screen between the page's bars. It
  scrolls the least that shows it, in the frame after, since a router first puts a new page at its top.
- On a screen under 512 px high the drawing shrinks, to 80 px at the least, so the words and the controls keep their room.

## Turning the screen

- Where the browser has full screen and an orientation lock (Android), a button enters full screen and locks the allowed
  orientation: the one way for a phone whose rotation lock is on. Elsewhere there is no button.
- The lock and the full screen the gate entered end with the gate's own unmount, with `isDisabled`, and when the user
  leaves full screen, also while the browser is still turning. A refusal leaves full screen and shows `refused`.

## Focus

The gate takes the focus only from a control it covers and gives it back when it lifts, unless the user moved it on.

## On the move

- Fold `gateDeviceOf` into `foundation/device`, beside `detectDeviceClass`: a class by the screen, not by the window.

## Verification

- [OrientationGate.test.ts](../../../../../tests/OrientationGate.test.ts): each case above, the kept state, the focus, the
  lock, its release and its refusal.
- The console's browser suite (`PipelineCanvas.browser.ts`): the whole gate between the bars at 320 × 454, 375 × 547 and
  402 × 714, with and without the demo's banner, in three languages.
- Not yet verified: a real Android phone with its rotation lock on, and a real foldable.
