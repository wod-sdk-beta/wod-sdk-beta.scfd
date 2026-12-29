import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { DeviceClass } from '@wod-sdk-beta/fe/foundation/device';
import { ScreenOrientationType } from '@wod-sdk-beta/fe/foundation/screen';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { h, nextTick, ref } from 'vue';
import { GateOrientation, OrientationGate } from '../src/to-extract/presentation/feedback/orientationGate';
import {
  gateDeviceOf,
  readGateDevice,
  isOrientationBlocked,
  type OrientationMeasure,
} from '../src/to-extract/presentation/feedback/orientationGate/OrientationDecision';

const { PortraitPrimary, LandscapePrimary } = ScreenOrientationType;
const phones = [DeviceClass.Phone];

function measure(more: Partial<OrientationMeasure> = {}): OrientationMeasure {
  return { shortSide: 390, isCoarsePointer: true, screenOrientation: PortraitPrimary, isPortraitWindow: true, ...more };
}

describe('the decision', () => {
  const isBlocked = (more: Partial<OrientationMeasure>, blocked: GateOrientation = GateOrientation.Portrait) =>
    isOrientationBlocked(measure(more), blocked, phones);

  it('blocks a phone held upright and passes the same phone on its side', () => {
    expect(isBlocked({})).toBe(true);
    expect(isBlocked({ screenOrientation: LandscapePrimary, isPortraitWindow: false })).toBe(false);
  });

  it('blocks a phone on its side when that is the blocked way', () => {
    expect(isBlocked({ screenOrientation: LandscapePrimary, isPortraitWindow: false }, GateOrientation.Landscape)).toBe(
      true,
    );
  });

  it('passes a narrow desktop window', () => {
    expect(isBlocked({ isCoarsePointer: false, shortSide: 1080, screenOrientation: LandscapePrimary })).toBe(false);
    expect(isBlocked({ isCoarsePointer: false })).toBe(false);
  });

  it('trusts the screen over a window that an open keyboard made wider than high', () => {
    expect(isBlocked({ isPortraitWindow: false })).toBe(true);
  });

  it('reads the window’s shape where the browser has no screen orientation', () => {
    expect(isBlocked({ screenOrientation: null })).toBe(true);
    expect(isBlocked({ screenOrientation: null, isPortraitWindow: false })).toBe(false);
  });

  it('passes a tablet and an opened foldable, and blocks a closed one', () => {
    expect(isBlocked({ shortSide: 768 })).toBe(false);
    expect(isBlocked({ shortSide: 673 })).toBe(false);
    expect(isBlocked({ shortSide: 344 })).toBe(true);
  });

  it('blocks a tablet for a caller that asks for tablets', () => {
    expect(isOrientationBlocked(measure({ shortSide: 768 }), GateOrientation.Portrait, [DeviceClass.Tablet])).toBe(
      true,
    );
  });

  it('never takes a browser that says nothing for a phone', () => {
    const silent = { isCoarsePointer: false, isPortraitWindow: false, screenOrientation: null };
    expect(gateDeviceOf(silent)).toBe(DeviceClass.Desktop);
    expect(gateDeviceOf({ ...silent, isCoarsePointer: true })).toBe(DeviceClass.Desktop);
  });
});

/** A phone as the browser describes it; `turnTo` turns it and `lock` is what the browser can lock. */
function stubPhone(type: string = PortraitPrimary, lock?: () => Promise<void>) {
  const listeners = new Set<() => void>();
  const orientation = {
    type,
    angle: 0,
    addEventListener: (_: string, listener: () => void) => listeners.add(listener),
    removeEventListener: (_: string, listener: () => void) => listeners.delete(listener),
    unlock: vi.fn(),
    ...(lock ? { lock } : {}),
  };
  vi.stubGlobal('screen', { width: 390, height: 844, orientation });
  vi.stubGlobal('matchMedia', (query: string) => ({
    matches: query.includes('coarse') || query.includes('portrait'),
    addEventListener() {},
    removeEventListener() {},
  }));
  return {
    orientation,
    async turnTo(next: string) {
      orientation.type = next;
      for (const listener of listeners) listener();
      await nextTick();
      await nextTick();
    },
  };
}

/** The document's full screen, as a browser that has one keeps it. */
function stubFullscreen() {
  let current: Element | null = null;
  const change = (element: Element | null) => {
    current = element;
    document.dispatchEvent(new Event('fullscreenchange'));
    return Promise.resolve();
  };
  const exit = vi.fn(() => change(null));
  Object.defineProperty(document, 'fullscreenElement', { configurable: true, get: () => current });
  Object.defineProperty(document, 'exitFullscreen', { configurable: true, value: exit });
  const enter = vi.fn(() => change(document.documentElement));
  Object.defineProperty(document.documentElement, 'requestFullscreen', { configurable: true, value: enter });
  return { enter, exit, leave: () => change(null) };
}

let wrapper: VueWrapper | undefined;
afterEach(() => {
  wrapper?.unmount();
  vi.unstubAllGlobals();
  for (const key of ['fullscreenElement', 'exitFullscreen']) Reflect.deleteProperty(document, key);
  Reflect.deleteProperty(document.documentElement, 'requestFullscreen');
});

async function mountGate(props: Record<string, unknown> = {}) {
  const count = ref(0);
  wrapper = mount(OrientationGate, {
    props: { blocked: GateOrientation.Portrait, labels: { turn: 'Turn it' }, ...props },
    slots: {
      default: () => h('button', { id: 'counter', onClick: () => (count.value += 1) }, String(count.value)),
      alternative: () => h('a', { href: '#cards' }, 'Cards'),
    },
    attachTo: document.body,
  });
  await nextTick();
  await nextTick();
  return wrapper;
}

const gateOf = (page: VueWrapper) => page.find('[data-orientation-gate]');
const turnButton = (page: VueWrapper) => gateOf(page).find('button');

describe('readGateDevice', () => {
  it('knows a phone before anything is mounted, however it is held', () => {
    stubPhone();
    expect(readGateDevice()).toBe(DeviceClass.Phone);
  });

  it('takes a browser that says nothing for a desktop', () => {
    vi.stubGlobal('matchMedia', undefined);
    vi.stubGlobal('screen', undefined);
    expect(readGateDevice()).toBe(DeviceClass.Desktop);
  });
});

describe('OrientationGate', () => {
  it('never blocks where the browser says nothing', async () => {
    const page = await mountGate();
    expect(gateOf(page).exists()).toBe(false);
    expect(page.get('[data-gated-screen]').attributes('inert')).toBeUndefined();
  });

  it('keeps the hidden screen mounted, inert and with its state', async () => {
    const phone = stubPhone(LandscapePrimary);
    const page = await mountGate();
    await page.get('#counter').trigger('click');
    await phone.turnTo(PortraitPrimary);
    expect(gateOf(page).text()).toContain('Cards');
    expect(page.get('[data-gated-screen]').attributes('inert')).toBeDefined();
    expect(page.get('[data-gated-screen]').classes()).toContain('hidden');
    await phone.turnTo(LandscapePrimary);
    expect(gateOf(page).exists()).toBe(false);
    expect(page.get('#counter').text()).toBe('1');
  });

  it('takes the focus from a control it covers and gives it back', async () => {
    const phone = stubPhone(LandscapePrimary);
    const page = await mountGate();
    page.get<HTMLElement>('#counter').element.focus();
    await phone.turnTo(PortraitPrimary);
    expect(document.activeElement).toBe(gateOf(page).element);
    await phone.turnTo(LandscapePrimary);
    expect(document.activeElement).toBe(page.get('#counter').element);
  });

  it('leaves the focus alone when it covers no focused control', async () => {
    const phone = stubPhone(LandscapePrimary);
    await mountGate();
    await phone.turnTo(PortraitPrimary);
    expect(document.activeElement).toBe(document.body);
  });

  it('lets the screen through while it is switched off', async () => {
    stubPhone();
    const page = await mountGate({ isDisabled: true });
    expect(gateOf(page).exists()).toBe(false);
    await page.setProps({ isDisabled: false });
    expect(gateOf(page).exists()).toBe(true);
  });

  it('offers no turn button where the browser cannot lock the screen', async () => {
    stubPhone();
    stubFullscreen();
    expect(turnButton(await mountGate()).exists()).toBe(false);
  });

  it('turns the screen in full screen and lets go of both when the gate goes away', async () => {
    const lock = vi.fn(() => Promise.resolve());
    const phone = stubPhone(PortraitPrimary, lock);
    const fullscreen = stubFullscreen();
    const page = await mountGate();
    await turnButton(page).trigger('click');
    await flushPromises();
    expect(fullscreen.enter).toHaveBeenCalledOnce();
    expect(lock).toHaveBeenCalledWith('landscape');
    await phone.turnTo(LandscapePrimary);
    expect(phone.orientation.unlock).not.toHaveBeenCalled();
    page.unmount();
    wrapper = undefined;
    expect(phone.orientation.unlock).toHaveBeenCalledOnce();
    expect(fullscreen.exit).toHaveBeenCalledOnce();
  });

  it('lets go of the lock when the user leaves full screen', async () => {
    const phone = stubPhone(PortraitPrimary, () => Promise.resolve());
    const fullscreen = stubFullscreen();
    await turnButton(await mountGate()).trigger('click');
    await flushPromises();
    await fullscreen.leave();
    expect(phone.orientation.unlock).toHaveBeenCalledOnce();
    expect(fullscreen.exit).not.toHaveBeenCalled();
  });

  it('leaves full screen and says what to do when the lock is refused', async () => {
    stubPhone(PortraitPrimary, () => Promise.reject(new DOMException('no', 'NotSupportedError')));
    const fullscreen = stubFullscreen();
    const page = await mountGate({ labels: { turn: 'Turn it', refused: 'Turn it by hand' } });
    await turnButton(page).trigger('click');
    await flushPromises();
    expect(fullscreen.exit).toHaveBeenCalledOnce();
    expect(page.get('[role="alert"]').text()).toBe('Turn it by hand');
  });

  it('leaves the full screen it entered after a second press on the button', async () => {
    let turned = () => {};
    const lock = vi.fn(() => new Promise<void>((resolve) => (turned = resolve)));
    stubPhone(PortraitPrimary, lock);
    const fullscreen = stubFullscreen();
    const page = await mountGate();
    await turnButton(page).trigger('click');
    await flushPromises();
    await turnButton(page).trigger('click');
    await flushPromises();
    turned();
    await flushPromises();
    page.unmount();
    wrapper = undefined;
    expect(fullscreen.exit).toHaveBeenCalledOnce();
  });

  it('keeps no lock that comes after the user left full screen', async () => {
    let turned = () => {};
    const phone = stubPhone(PortraitPrimary, () => new Promise<void>((resolve) => (turned = resolve)));
    const fullscreen = stubFullscreen();
    await turnButton(await mountGate()).trigger('click');
    await flushPromises();
    await fullscreen.leave();
    turned();
    await flushPromises();
    expect(phone.orientation.unlock).toHaveBeenCalledOnce();
  });
});
