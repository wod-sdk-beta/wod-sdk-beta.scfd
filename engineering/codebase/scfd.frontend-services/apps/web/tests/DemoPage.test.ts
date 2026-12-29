import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, expect, it, vi } from 'vitest';
import AppRoot from '../src/bootstrap/AppRoot.vue';
import { createWebRouter } from '../src/bootstrap/router/Routes';
import { RouterHistoryMode } from '@wod-sdk-beta/fe/router';

/** The demo's Afisha.uz Settings. */
const AfishaSettings = '/sources/00000000-0000-4000-8000-000000000200/settings';

afterEach(() => {
  vi.unstubAllEnvs();
  vi.unstubAllGlobals();
});

it('opens the demo console without a key or backend and resets its state', async () => {
  vi.stubEnv('MODE', 'demo');
  const fetch = vi.fn(() => {
    throw new Error('The demo must not use the network');
  });
  vi.stubGlobal('fetch', fetch);
  const router = createWebRouter(RouterHistoryMode.Memory);
  await router.push(AfishaSettings);
  await router.isReady();
  const wrapper = mount(AppRoot, { global: { plugins: [router] }, attachTo: document.body });
  const state = () => wrapper.get('header[aria-label="Source"] [data-source-state]').text();
  try {
    await vi.waitFor(() => expect(wrapper.text()).toContain('Afisha, from an adapter release'));
    expect(wrapper.get('[aria-label="Demo mode"]').text()).toContain('synthetic data');
    expect(state()).toContain('Idle');
    expect(wrapper.find('input[type="password"]').exists()).toBe(false);
    const collect = () => wrapper.get('[data-section$="/ru/fashion"] input');
    const isCollected = () => (collect().element as HTMLInputElement).checked;
    const initial = isCollected();
    await collect().trigger('click');
    await flushPromises();
    await vi.waitFor(() => expect(isCollected()).toBe(!initial));
    const notices = () => document.body.querySelector('[role="region"][data-toast-position]');
    expect(notices()?.textContent).toContain('Fashion is no longer collected.');
    expect(wrapper.text()).not.toContain('Fashion is no longer collected.');
    await router.push('/sources');
    expect(notices()?.textContent).toContain('Fashion is no longer collected.');
    await router.push(AfishaSettings);
    const reset = wrapper.findAll('button').find((button) => button.text() === 'Reset demo')!;
    await reset.trigger('click');
    await vi.waitFor(() => expect(isCollected()).toBe(initial));
    expect(state()).toContain('Idle');
    expect(fetch).not.toHaveBeenCalled();
  } finally {
    wrapper.unmount();
  }
});

it('names everything the demo operator may do on the Access page', async () => {
  vi.stubEnv('MODE', 'demo');
  const router = createWebRouter(RouterHistoryMode.Memory);
  await router.push('/access');
  await router.isReady();
  const wrapper = mount(AppRoot, { global: { plugins: [router] }, attachTo: document.body });
  try {
    await vi.waitFor(() => expect(wrapper.find('[aria-label="This session"]').exists()).toBe(true));
    expect(wrapper.find('[aria-label="Allowed"]').exists()).toBe(true);
    expect(wrapper.find('[aria-label="Not allowed"]').exists()).toBe(false);
  } finally {
    wrapper.unmount();
  }
});
