import { flushPromises, mount } from '@vue/test-utils';
import {
  DeviceClass,
  DeviceClassAttribute,
  DeviceClassKey,
  type DeviceClassState,
} from '@wow-two-beta/fe/foundation/device';
import { RouterHistoryMode } from '@wow-two-beta/fe/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, inject } from 'vue';
import AppRoot from '../src/bootstrap/AppRoot.vue';
import { createWebRouter } from '../src/bootstrap/router/Routes';

const wrappers: ReturnType<typeof mount>[] = [];

/** A device as the media queries see it: viewport size and whether the primary pointer is a finger. */
interface Device {
  readonly width: number;
  readonly height: number;
  readonly isCoarse: boolean;
}

const Desktop: Device = { width: 1440, height: 900, isCoarse: false };
const Tablet: Device = { width: 820, height: 1180, isCoarse: true };
const LandscapePhone: Device = { width: 844, height: 390, isCoarse: true };
const PortraitPhone: Device = { width: 390, height: 844, isCoarse: true };

/** Answers one media query for a device; only the features the fe sdk's device class and `AppFrame` ask. */
function matches(query: string, device: Device) {
  const number = Number(/:\s*(\d+(?:\.\d+)?)px/.exec(query)?.[1]);
  if (query.includes('min-width')) return device.width >= number;
  if (query.includes('max-height')) return device.height <= number;
  if (query.includes('pointer: coarse')) return device.isCoarse;
  if (query.includes('pointer: fine')) return !device.isCoarse;
  if (query.includes('hover: hover')) return !device.isCoarse;
  return false;
}

/** Stands in `matchMedia` for the device `setDevice` names, and tells the listeners when it changes. */
function stubMatchMedia(initial: Device) {
  let device = initial;
  const lists = new Set<{ query: string; listeners: Set<(event: { matches: boolean }) => void> }>();
  vi.stubGlobal(
    'matchMedia',
    vi.fn((query: string) => {
      const list = { query, listeners: new Set<(event: { matches: boolean }) => void>() };
      lists.add(list);
      return {
        media: query,
        get matches() {
          return matches(query, device);
        },
        addEventListener: (_type: string, listener: (event: { matches: boolean }) => void) =>
          list.listeners.add(listener),
        removeEventListener: (_type: string, listener: (event: { matches: boolean }) => void) =>
          list.listeners.delete(listener),
      };
    }),
  );
  return {
    setDevice(next: Device) {
      device = next;
      for (const list of lists)
        for (const listener of list.listeners) listener({ matches: matches(list.query, device) });
    },
  };
}

beforeEach(() => {
  vi.stubEnv('MODE', 'demo');
  vi.stubGlobal('fetch', vi.fn());
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.localStorage.clear();
  document.body.innerHTML = '';
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

/**
 * Mounts the root at `path` (the console's own routes, plus a bare probe route that hands back the device class the
 * root provided).
 */
async function mountRoot(device: Device, path = '/device-probe') {
  const media = stubMatchMedia(device);
  let provided: DeviceClassState | null | undefined;
  const Probe = defineComponent({
    name: 'DeviceProbe',
    setup() {
      provided = inject(DeviceClassKey, null);
      return () => h('p', 'probe');
    },
  });
  const router = createWebRouter(RouterHistoryMode.Memory);
  router.addRoute({ path: '/device-probe', name: 'device-probe', component: Probe });
  await router.push(path);
  await router.isReady();
  const wrapper = mount(AppRoot, { global: { plugins: [router] }, attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  return { media, wrapper, provided: () => provided };
}

/** The class `provideDeviceTargets` keeps on `<html>`. */
function documentClass() {
  return document.documentElement.getAttribute(DeviceClassAttribute);
}

/** The phone navigation's More tab: only the phone bar has it. */
function phoneBar(wrapper: ReturnType<typeof mount>) {
  return wrapper.find('button[aria-haspopup="dialog"]');
}

describe('console device class', () => {
  it('provides the device class from the root and marks the document with it', async () => {
    const { provided } = await mountRoot(Desktop);
    expect(provided()).toBeTruthy();
    expect(provided()?.effective.value).toBe(DeviceClass.Desktop);
    expect(documentClass()).toBe('desktop');
  });

  it.each([
    ['a desktop', Desktop, DeviceClass.Desktop],
    ['a tablet', Tablet, DeviceClass.Tablet],
    ['a portrait phone', PortraitPhone, DeviceClass.Phone],
    ['a landscape phone', LandscapePhone, DeviceClass.Phone],
  ])('serves %s its own class, for the console declares all three', async (_name, device, served) => {
    const { provided } = await mountRoot(device);
    expect(provided()?.detected.value).toBe(served);
    expect(provided()?.effective.value).toBe(served);
    expect(documentClass()).toBe(served);
  });

  it('follows a rotation without a reload', async () => {
    const { media, provided } = await mountRoot(PortraitPhone);
    expect(documentClass()).toBe('phone');
    media.setDevice({ width: 844, height: 390, isCoarse: true });
    await flushPromises();
    expect(provided()?.isShortHeight.value).toBe(true);
    expect(documentClass()).toBe('phone');
    media.setDevice(Tablet);
    await flushPromises();
    expect(documentClass()).toBe('tablet');
  });

  it('removes the document class when the root unmounts', async () => {
    const { wrapper } = await mountRoot(Desktop);
    expect(documentClass()).toBe('desktop');
    wrapper.unmount();
    wrappers.splice(0);
    expect(documentClass()).toBeNull();
  });
});

describe('console frame by device class', () => {
  it('shows the phone navigation on a landscape phone, though its viewport is wide', async () => {
    const { wrapper } = await mountRoot(LandscapePhone, '/');
    expect(LandscapePhone.width).toBeGreaterThanOrEqual(768);
    await vi.waitFor(() => expect(phoneBar(wrapper).exists()).toBe(true));
    expect(phoneBar(wrapper).text()).toBe('More');
  });

  it('shows the phone navigation on a portrait phone', async () => {
    const { wrapper } = await mountRoot(PortraitPhone, '/');
    await vi.waitFor(() => expect(phoneBar(wrapper).exists()).toBe(true));
  });

  it.each([
    ['a desktop', Desktop],
    ['a tablet', Tablet],
  ])('keeps the sidebar and no bottom bar on %s', async (_name, device) => {
    const { wrapper } = await mountRoot(device, '/');
    await vi.waitFor(() => expect(wrapper.find('nav[aria-label="Console"]').exists()).toBe(true));
    expect(phoneBar(wrapper).exists()).toBe(false);
  });

  it('swaps the sidebar for the phone navigation when a tablet turns into a landscape phone', async () => {
    const { media, wrapper } = await mountRoot(Desktop, '/');
    await vi.waitFor(() => expect(wrapper.find('nav[aria-label="Console"]').exists()).toBe(true));
    expect(phoneBar(wrapper).exists()).toBe(false);
    media.setDevice(LandscapePhone);
    await vi.waitFor(() => expect(phoneBar(wrapper).exists()).toBe(true));
  });
});
