import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { defineComponent, h } from 'vue';
import { RouterLink, createMemoryHistory, createRouter } from 'vue-router';
import PhoneNav from '../src/presentation/shell/PhoneNav.vue';
import { ConsoleSections } from '../src/presentation/shell/ConsoleDestinations';

const wrappers: ReturnType<typeof mount>[] = [];

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  document.body.innerHTML = '';
});

/** The sidebar needs the console session; the sheet's content is checked by its Access link. */
const ConsoleNavStub = defineComponent({
  name: 'ConsoleNav',
  setup: () => () => h(RouterLink, { to: { name: 'access' } }, () => 'Access'),
});

const names = [
  ...ConsoleSections.flatMap((section) => section.destinations.map((item) => item.route)),
  'source-posts',
  'pipeline-stage',
];

/** Mounts the bar at the named route over memory history. */
async function renderAt(name: string) {
  const router = createRouter({
    history: createMemoryHistory(),
    routes: names.map((route) => ({ path: `/${route}`, name: route, component: { render: () => null } })),
  });
  await router.push({ name });
  await router.isReady();
  const wrapper = mount(PhoneNav, {
    attachTo: document.body,
    global: { plugins: [router], stubs: { ConsoleNav: ConsoleNavStub } },
  });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

/** The label of the item marked as the current place. */
function current(wrapper: Awaited<ReturnType<typeof renderAt>>) {
  return wrapper.findAll('li [aria-current="page"]').map((item) => item.text());
}

describe('phone navigation', () => {
  it('lists Home, Sources, Pipelines, Subjects and More in order', async () => {
    const wrapper = await renderAt('home');
    expect(wrapper.find('[aria-label="Console"]').exists()).toBe(true);
    expect(wrapper.findAll('li').map((item) => item.text())).toEqual([
      'Home',
      'Content sources',
      'Pipelines',
      'Subjects',
      'More',
    ]);
    expect(current(wrapper)).toEqual(['Home']);
  });

  it('counts a source tab as Sources and a pipeline stage as Pipelines', async () => {
    expect(current(await renderAt('source-posts'))).toEqual(['Content sources']);
    expect(current(await renderAt('pipeline-stage'))).toEqual(['Pipelines']);
  });

  it('marks More for a page outside the four and opens the sheet with the full navigation', async () => {
    const wrapper = await renderAt('access');
    expect(current(wrapper)).toEqual(['More']);
    expect(document.body.textContent).not.toContain('Console navigation');
    await wrapper.get('button').trigger('click');
    await flushPromises();
    expect(document.body.textContent).toContain('Console navigation');
    expect(document.body.querySelector('a[href="/access"]')).not.toBeNull();
  });
});
