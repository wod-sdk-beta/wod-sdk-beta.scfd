import { flushPromises, mount } from '@vue/test-utils';
import { RouterHistoryMode } from '@wod-sdk-beta/fe/router';
import { afterEach, describe, expect, it, vi } from 'vitest';
import AppRoot from '../src/bootstrap/AppRoot.vue';
import GalleryViewSwitch from '../src/presentation/shell/GalleryViewSwitch.vue';
import { createWebRouter } from '../src/bootstrap/router/Routes';
import { spokenText } from './SpokenText';

const wrappers: ReturnType<typeof mount>[] = [];

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.unstubAllGlobals();
});

const status = { data: { service: 'scfd', status: 'ok', version: '0.1.4+abc1234' } };

/** Answers the status probe and requires a key for registry reads. */
function answer(input: RequestInfo | URL) {
  const url = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
  if (url.pathname === '/api/console/access')
    return Response.json({ data: { isIdentityEnabled: false, hasAccess: false, isOperator: false, scopes: [] } });
  return url.pathname === '/api/system/status'
    ? Response.json(status)
    : Response.json({ title: 'Unauthorized' }, { status: 401 });
}

/** Mounts the app at `path`, routed as in the browser but over memory history. */
async function renderAt(path: string) {
  const router = createWebRouter(RouterHistoryMode.Memory);
  await router.push(path);
  await router.isReady();
  const wrapper = mount(AppRoot, { global: { plugins: [router] } });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

describe('console route', () => {
  it('shows the running versions and composes the reusable console connection panel', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (input: RequestInfo | URL) => answer(input)),
    );
    const wrapper = await renderAt('/');

    expect(wrapper.get('svg[aria-label="SCFD"]').attributes('role')).toBe('img');
    // The symbol is the decorative drawing beside the named lettering, in the same logo.
    const logo = wrapper.get('svg[aria-label="SCFD"]').element.parentElement!;
    expect(logo.querySelectorAll('svg[aria-hidden="true"] path')).toHaveLength(2);
    expect(wrapper.get('[aria-label="App version"]').text()).toBe('app test');
    expect(wrapper.get('[aria-label="API version"]').text()).toBe('api 0.1.4');
    expect(wrapper.get('[aria-label="API version"]').attributes('title')).toBe('0.1.4+abc1234');
    expect(wrapper.text()).toContain('Connect to SCFD');
    expect(wrapper.find('input[type="password"]').exists()).toBe(true);
    expect(wrapper.find('[role="alert"]').exists()).toBe(false);
  });
});

describe('gallery view switch', () => {
  it('names both choices Cards and Rows, their icons hidden from a screen reader', () => {
    // `ConsoleLooks.browser.ts` shows that a phone draws the icons alone.
    const wrapper = mount(GalleryViewSwitch);
    wrappers.push(wrapper);
    const choices = wrapper.findAll('button');
    expect(choices.map((choice) => spokenText(choice.element))).toEqual(['Cards', 'Rows']);
    for (const choice of choices) expect(choice.get('svg').attributes('aria-hidden')).toBe('true');
  });
});
