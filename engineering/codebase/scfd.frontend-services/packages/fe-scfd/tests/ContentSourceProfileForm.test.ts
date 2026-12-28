import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, shallowRef } from 'vue';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { TextInput } from '@wod-sdk-beta/fe/presentation/forms';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import ContentSourceSettingsTab from '../src/admin/scfdConsole/ContentSourceSettingsTab.vue';
import ContentSourcePipelinesTab from '../src/admin/scfdConsole/ContentSourcePipelinesTab.vue';
import ContentSourceHeader from '../src/admin/scfdConsole/ContentSourceHeader.vue';
import ContentSourceProfileForm from '../src/admin/scfdConsole/ContentSourceProfileForm.vue';
import { profileLimitValue, contentSourceProfileSchema } from '../src/admin/scfdConsole/ContentSourceProfileSchema';
import type { ModelProcessingModeType, PipelineModel, ContentSourceOverviewModel } from '../src/contracts';
import { createScfdClient } from '../src/kit';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const schema = {
  type: 'object',
  properties: {
    url: { type: 'string', format: 'uri', title: 'Publisher profile URL', description: 'A public profile URL.' },
  },
  required: ['url'],
  limits: {
    pageSize: { minimum: 1, maximum: 50, default: 25, title: 'Posts per page' },
    maxPages: { minimum: 1, maximum: 50, default: 4, title: 'Pages per run' },
  },
};
const postsSchema = {
  ...schema,
  limits: {
    maxItems: {
      minimum: 1,
      maximum: 2000,
      default: 100,
      title: 'Posts per run',
      description: 'Checks up to this many recent posts. Existing posts count.',
      legacyProduct: [
        { key: 'pageSize', default: 25 },
        { key: 'maxPages', default: 4 },
      ],
    },
  },
};
const source: ContentSourceOverviewModel = {
  contentSourceId: 'source-ig',
  isAvailable: true,
  name: 'Instagram',
  key: 'www_instagram_com',
  platformInstanceType: 'instagram',
  url: 'https://www.instagram.com/',
  readMethod: 'api',
  status: 'idle',
  contentSourceStatus: 'active',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'www.instagram.com', minDelayMs: 5000, consecutiveFailures: 0 },
};
const existing: PipelineModel = {
  id: 'profile-1',
  contentSourceId: source.contentSourceId,
  scopeKey: 'saved-profile-key',
  name: 'Saved publisher',
  status: 'active',
  isPinned: true,
  aiModeType: 'off',
  scope: { url: 'https://www.instagram.com/example/', isRestrictedToPath: false, parameters: {} },
  limits: { maxPages: 4, pageSize: 25 },
  steps: {},
  createdAtUtc: '2026-11-17T00:00:00Z',
  schedules: [
    { id: 'schedule-1', type: 'capture', modeType: 'interval', every: 'PT12H', timeZone: 'UTC', isEnabled: false },
  ],
};

function mountProfiles(
  initial: readonly PipelineModel[] = [],
  options: {
    ready?: boolean;
    capabilitiesUnavailable?: boolean;
    isContentSourceDown?: boolean;
    canRun?: boolean;
    workerEnabled?: boolean;
    publisher?: { name: string; handle: string };
    surface?: 'settings' | 'pipelines';
    /** This host has not loaded the source's package: no reader, so no work types and no profile URL to require. */
    unloaded?: boolean;
    /** The account's role; a case that names it also holds the run and manage scopes. */
    isOperator?: boolean;
  } = {},
) {
  let pipelines = [...initial];
  const modelProcessing: ModelProcessingModeType = 'auto';
  let capabilitiesUnavailable = options.capabilitiesUnavailable;
  const shownContentSource = {
    ...source,
    ...(options.publisher
      ? {
          name: options.publisher.name,
          key: options.publisher.handle,
          url: `https://www.instagram.com/${options.publisher.handle}/`,
        }
      : {}),
    ...(options.isContentSourceDown ? { contentSourceStatus: 'unavailable' as const } : {}),
    ...(options.unloaded ? { isAvailable: false } : {}),
    sections: initial
      .filter((pipeline) => pipeline.contentSourceId === source.contentSourceId)
      .map((pipeline) => ({
        pipelineId: pipeline.id,
        name: pipeline.name ?? source.name,
        url: pipeline.scope.url,
        isCollecting: false,
        isPaused: pipeline.status === 'paused',
        posts: 0,
        subscribers: 0,
      })),
  };
  const fixedUrl = options.publisher ? `https://www.instagram.com/${options.publisher.handle}/` : undefined;
  const runs: { id: string; pipelineId: string; type: string; status: string; queuedAtUtc: string }[] = [];
  const writes: { path: string; method: string; body: Record<string, unknown> }[] = [];
  const fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const path = new URL(String(input), 'https://scfd.example.test').pathname;
    const method = init?.method ?? 'GET';
    if (method !== 'GET') {
      const body = JSON.parse(String(init?.body ?? '{}')) as Record<string, unknown>;
      writes.push({ path, method, body });
      if (method === 'POST' && path === '/api/pipelines') {
        const created = { ...existing, ...body, id: 'created-profile' } as PipelineModel;
        pipelines.push(created);
        return Response.json({ data: created });
      }
      if (method === 'PUT' && path === '/api/pipelines/profile-1') {
        pipelines = [{ ...existing, ...body } as PipelineModel];
        return Response.json({ data: pipelines[0] });
      }
      if (method === 'POST' && path === '/api/pipelines/profile-1/pause') {
        pipelines = [{ ...existing, status: body.paused ? 'paused' : 'active' }];
        return Response.json({ data: pipelines[0] });
      }
      if (method === 'POST' && path === '/api/runs') {
        const run = {
          id: 'run-1',
          pipelineId: String(body.pipelineId),
          type: String(body.type),
          status: 'queued',
          queuedAtUtc: '2026-11-17T00:00:00Z',
        };
        runs.push(run);
        return Response.json({ data: run });
      }
      throw new Error(`Unexpected write: ${method} ${path}`);
    }
    if (path.endsWith('/capabilities')) {
      if (capabilitiesUnavailable) return new Response(null, { status: 503 });
      return Response.json({
        data: {
          contentSourceId: source.contentSourceId,
          adapterKey: 'instagram',
          canScopeByPath: true,
          workTypes: options.unloaded ? [] : ['capture'],
          configuration: {
            displayName: 'Instagram',
            readinessType: options.ready === false ? 'configurationRequired' : 'ready',
            scopeSchema: options.unloaded
              ? { ...schema, required: [] }
              : fixedUrl
                ? { ...postsSchema, properties: { url: { ...schema.properties.url, const: fixedUrl } } }
                : schema,
          },
        },
      });
    }
    const data =
      path === '/api/content-sources'
        ? [
            {
              id: source.contentSourceId,
              status: 'active',
              key: shownContentSource.key,
              platformInstanceType: 'instagram',
              url: shownContentSource.url,
              readMethod: 'api',
              name: shownContentSource.name,
              modelProcessingModeType: modelProcessing,
            },
          ]
        : path === '/api/content-sources/overview'
          ? [shownContentSource]
          : path === '/api/pipelines'
            ? pipelines
            : path === '/api/runs'
              ? runs
              : [];
    return Response.json({ data });
  });
  const Root = defineComponent({
    setup: () => () =>
      h(
        ScfdConsoleProvider,
        {
          client: createScfdClient({ fetch }),
          isOperator: options.isOperator ?? true,
          refreshIntervalMs: 0,
          localWorkerEnabled: options.workerEnabled ?? true,
          ...(options.isOperator !== undefined ? { permissions: ['pipelines:run', 'pipelines:manage'] } : {}),
          ...(options.canRun === false ? { permissions: ['pipelines:manage', 'sources:manage'] } : {}),
        },
        {
          default: () => [
            ...(options.publisher ? [h(ContentSourceHeader, { source: shownContentSource })] : []),
            h(options.surface === 'pipelines' ? ContentSourcePipelinesTab : ContentSourceSettingsTab, {
              source: shownContentSource,
            }),
          ],
        },
      ),
  });
  const wrapper = mount(Root, { attachTo: document.body });
  wrappers.push(wrapper);
  /** Lets a capabilities read that keeps failing succeed from the next request on. */
  const recoverCapabilities = () => {
    capabilitiesUnavailable = false;
  };
  return { wrapper, writes, fetch, recoverCapabilities };
}

describe('stored source profiles', () => {
  it('saves a pinned profile with schema defaults and no schedules or run request', async () => {
    const { wrapper, writes } = mountProfiles();
    await flushPromises();
    const form = wrapper.get('form[aria-label="Add profile"]');
    expect(form.text()).toContain('Publisher profile URL');
    expect(form.findAll('input[type="number"]').map((input) => (input.element as HTMLInputElement).value)).toEqual([
      '25',
      '4',
    ]);
    await form.get('input[type="url"]').setValue('https://www.instagram.com/example/');
    await form.trigger('submit');
    await flushPromises();
    expect(writes).toEqual([
      {
        path: '/api/pipelines',
        method: 'POST',
        body: {
          contentSourceId: source.contentSourceId,
          name: 'example',
          scope: { url: existing.scope.url, isRestrictedToPath: false, parameters: {} },
          limits: { pageSize: 25, maxPages: 4 },
          isPinned: true,
          aiModeType: 'off',
          schedules: [],
        },
      },
    ]);
    expect(wrapper.findAll('form[aria-label="Profile limits"]')).toHaveLength(1);
    expect(wrapper.text()).toContain('No collection is scheduled.');
  });

  it.each([
    ['https://publisher.example.test/people/Some%20Publisher/', 'people/Some Publisher'],
    ['https://publisher.example.test/', 'https://publisher.example.test/'],
  ])('names a custom profile from its URL without a provider-specific rule: %s', async (url, name) => {
    const { wrapper, writes } = mountProfiles();
    await flushPromises();
    const form = wrapper.get('form[aria-label="Add profile"]');
    await form.get('input[type="url"]').setValue(url);
    await form.trigger('submit');
    await flushPromises();
    expect(writes[0]?.body.name).toBe(name);
  });

  it('changes run bounds without replacing scope, name or schedules', async () => {
    const { wrapper, writes } = mountProfiles([existing]);
    await flushPromises();
    const form = wrapper.get('form[aria-label="Profile limits"]');
    const numbers = form.findAll('input[type="number"]');
    await numbers[0]!.setValue('10');
    await numbers[1]!.setValue('2');
    await form.trigger('submit');
    await flushPromises();
    expect(writes).toEqual([
      {
        path: '/api/pipelines/profile-1',
        method: 'PUT',
        body: {
          name: existing.name,
          scope: existing.scope,
          schedules: [{ type: 'capture', modeType: 'interval', every: 'PT12H', timeZone: 'UTC', isEnabled: false }],
          limits: { pageSize: 10, maxPages: 2 },
        },
      },
    ]);
  });

  it('rejects empty and out-of-range limits without writing', async () => {
    const { wrapper, writes } = mountProfiles([existing]);
    await flushPromises();
    const form = wrapper.get('form[aria-label="Profile limits"]');
    const size = form.get('input[type="number"]');
    expect(size.attributes()).toMatchObject({ min: '1', max: '50', step: '1' });
    for (const value of ['', '0', '51', '1.5']) {
      await size.setValue(value);
      await form.trigger('submit');
      await flushPromises();
    }
    expect(writes).toEqual([]);
  });

  it('enables a saved profile without creating a schedule', async () => {
    const { wrapper, writes } = mountProfiles([{ ...existing, status: 'paused', schedules: [] }]);
    await flushPromises();
    await wrapper.get('[aria-label="Enable Saved publisher"]').trigger('click');
    await flushPromises();
    expect(writes).toEqual([{ path: '/api/pipelines/profile-1/pause', method: 'POST', body: { isPaused: false } }]);
  });

  it('queues one capture for an unscheduled profile without writing a schedule', async () => {
    const { wrapper, writes } = mountProfiles([{ ...existing, schedules: [] }]);
    await flushPromises();
    const capture = wrapper.get('[aria-label="Capture Saved publisher now"]');
    await capture.trigger('click');
    await flushPromises();
    expect(writes).toEqual([{ path: '/api/runs', method: 'POST', body: { pipelineId: existing.id, type: 'capture' } }]);
    expect((capture.element as HTMLButtonElement).disabled).toBe(true);
  });

  it.each([
    { ready: false },
    { isContentSourceDown: true },
    { canRun: false },
    { workerEnabled: false },
    { pipelinePaused: true },
  ])('blocks a capture when its gate is closed: %j', async (options) => {
    const { wrapper, writes } = mountProfiles(
      [{ ...existing, status: 'pipelinePaused' in options ? 'paused' : 'active', schedules: [] }],
      options,
    );
    await flushPromises();
    const capture = wrapper.find('[aria-label="Capture Saved publisher now"]');
    if (capture.exists()) {
      expect((capture.element as HTMLButtonElement).disabled).toBe(true);
      await capture.trigger('click');
    }
    expect(writes).toEqual([]);
  });

  it('keeps a saved profile and its switch for a source this host has not loaded, and offers no capture', async () => {
    const { wrapper, writes } = mountProfiles([{ ...existing, status: 'paused', schedules: [] }], {
      unloaded: true,
      surface: 'pipelines',
    });
    await flushPromises();
    expect(wrapper.text()).toContain('This host has not loaded the package that reads this source.');
    expect(wrapper.text()).not.toContain('Capture settings are unavailable');
    expect(wrapper.text()).not.toContain('cannot collect on this server yet');
    expect(wrapper.text()).not.toContain('Capture now runs once');
    const capture = wrapper.get('[aria-label="Capture Saved publisher now"]');
    expect((capture.element as HTMLButtonElement).disabled).toBe(true);

    await wrapper.get('[aria-label="Enable Saved publisher"]').trigger('click');
    await flushPromises();
    expect(writes).toEqual([{ path: '/api/pipelines/profile-1/pause', method: 'POST', body: { isPaused: false } }]);
  });

  it.each([
    { isOperator: true, isOffered: true },
    { isOperator: false, isOffered: false },
  ])('offers the profile actions to an operator alone, whatever the scopes: %j', async ({ isOperator, isOffered }) => {
    const { wrapper } = mountProfiles([{ ...existing, status: 'paused', schedules: [] }], {
      isOperator,
      surface: 'pipelines',
    });
    await flushPromises();
    expect(wrapper.text()).toContain('Saved publisher');
    expect(wrapper.find('[aria-label="Capture Saved publisher now"]').exists()).toBe(isOffered);
    expect(wrapper.find('[aria-label="Enable Saved publisher"]').exists()).toBe(isOffered);
    expect(wrapper.find('form').exists()).toBe(isOffered);
    expect(wrapper.text().includes('Capture now runs once')).toBe(isOffered);
    // Without the switch, a pill says what it showed.
    expect(wrapper.find('[data-pipeline-state="paused"]').exists()).toBe(!isOffered);
  });

  it('says why in Settings for a source this host has not loaded, and keeps its saved section', async () => {
    const { wrapper } = mountProfiles([existing], { unloaded: true, surface: 'settings' });
    await flushPromises();
    expect(wrapper.text()).toContain('This host has not loaded the package that reads this source.');
    expect(wrapper.text()).not.toContain('cannot collect on this server yet');
    expect(wrapper.text()).not.toContain('lists no sections');
    expect(wrapper.find('[data-section="Saved publisher"]').exists()).toBe(true);
    expect(wrapper.text()).not.toContain('from an adapter release');
  });

  it('offers URL creation only for a required URL schema with valid bounds', () => {
    expect(contentSourceProfileSchema({ sections: [] })).toBeUndefined();
    expect(contentSourceProfileSchema({ ...schema, required: [] })).toBeUndefined();
    expect(
      contentSourceProfileSchema({ ...schema, limits: { pageSize: { minimum: 1, maximum: 50, default: 51 } } }),
    ).toBeUndefined();
  });

  it.each([
    { name: 'Teplo Fest', handle: 'teplofest' },
    { name: 'Teplo Store', handle: 'teplostore_2022' },
  ])('shows Capture and Post Content Processing for $name with its saved profile limits', async (publisher) => {
    const url = `https://www.instagram.com/${publisher.handle}/`;
    const pipeline = { ...existing, name: publisher.name, scope: { ...existing.scope, url }, schedules: [] };
    const other = { ...existing, id: 'other-pipeline', contentSourceId: 'another-source', name: 'Another publisher' };
    const { wrapper, writes } = mountProfiles([pipeline, other], { publisher, surface: 'pipelines' });
    await flushPromises();
    expect(wrapper.get('h1').text()).toContain(publisher.name);
    expect(wrapper.get('a[target="_blank"]').attributes('href')).toBe(url);
    expect(wrapper.find('input[type="url"]').exists()).toBe(false);
    expect(wrapper.find('form[aria-label="Add profile"]').exists()).toBe(false);
    expect(wrapper.find('form[aria-label="Create pipeline"]').exists()).toBe(false);
    expect(wrapper.text()).not.toContain('Another publisher');
    expect(wrapper.text()).not.toContain('Collect now');
    expect(wrapper.findAll('h2').map((heading) => heading.text())).toEqual(['Capture', 'Post Content Processing']);
    expect(wrapper.text()).toContain('New posts are queued for tagging automatically.');
    const limits = wrapper.get('form[aria-label="Profile limits"]');
    expect(limits.findAll('input[type="number"]')).toHaveLength(1);
    expect(limits.text()).toContain('Posts per run');
    expect(limits.text()).not.toContain('Posts per page');
    expect(limits.text()).not.toContain('Pages per run');
    await limits.get('input[type="number"]').setValue('7');
    await limits.trigger('submit');
    await flushPromises();
    expect(writes[0]).toEqual({
      path: '/api/pipelines/profile-1',
      method: 'PUT',
      body: {
        name: publisher.name,
        scope: pipeline.scope,
        schedules: [],
        limits: { maxItems: 7 },
      },
    });
    await wrapper.get(`[aria-label="Capture ${publisher.name} now"]`).trigger('click');
    await flushPromises();
    expect(writes[1]).toEqual({
      path: '/api/runs',
      method: 'POST',
      body: { pipelineId: pipeline.id, type: 'capture' },
    });
  });

  it('keeps Capture and Post Content Processing visible when the Instagram capabilities request fails', async () => {
    const publisher = { name: 'Teplo Store', handle: 'teplostore_2022' };
    const pipeline = { ...existing, scope: { ...existing.scope, url: 'https://www.instagram.com/teplostore_2022/' } };
    const { wrapper, writes, fetch, recoverCapabilities } = mountProfiles([pipeline], {
      publisher,
      surface: 'pipelines',
      capabilitiesUnavailable: true,
    });
    await flushPromises();

    expect(wrapper.findAll('h2').map((heading) => heading.text())).toEqual(['Capture', 'Post Content Processing']);
    expect(wrapper.text()).toContain('The capture settings could not be loaded.');
    expect(fetch.mock.calls.some(([input]) => String(input).includes('/stages'))).toBe(false);

    const retry = wrapper.findAll('button').find((button) => button.text() === 'Retry')!;
    recoverCapabilities();
    await retry.trigger('click');
    await flushPromises();
    expect(wrapper.get('[aria-label="Capture Saved publisher now"]').attributes('disabled')).toBeUndefined();

    const labels = wrapper
      .findAllComponents(ChoicePicker)
      .map((item: { props: () => unknown }) => (item.props() as { label: string }).label);
    expect(labels).not.toContain('Model processing for Teplo Store');
    expect(wrapper.text()).toContain('Automatic');
    expect(writes).toEqual([]);
  });

  it('creates only the bound publisher pipeline when no pipeline exists', async () => {
    const publisher = { name: 'Teplo Store', handle: 'teplostore_2022' };
    const { wrapper, writes } = mountProfiles([], { publisher, surface: 'pipelines' });
    await flushPromises();
    const form = wrapper.get('form[aria-label="Create pipeline"]');
    expect(form.find('input[type="url"]').exists()).toBe(false);
    await form.trigger('submit');
    await flushPromises();
    expect(writes).toHaveLength(1);
    expect(writes[0]?.body).toMatchObject({
      contentSourceId: source.contentSourceId,
      scope: { url: 'https://www.instagram.com/teplostore_2022/', isRestrictedToPath: false, parameters: {} },
      limits: { maxItems: 100 },
      schedules: [],
    });
    expect(wrapper.find('form[aria-label="Create pipeline"]').exists()).toBe(false);
  });

  it('keeps fixed publisher settings read-only and links to its pipeline controls', async () => {
    const { wrapper } = mountProfiles([], { publisher: { name: 'Teplo Fest', handle: 'teplofest' } });
    await flushPromises();
    expect(wrapper.find('input[type="url"]').exists()).toBe(false);
    expect(wrapper.text()).toContain('Manage publisher pipeline');
    expect(wrapper.text()).not.toContain('Add profile');
  });

  it.each([
    [{ pageSize: 1, maxPages: 1 }, 1],
    [{}, 100],
    [{ pageSize: 1, maxPages: 1, maxItems: 150 }, 150],
    [{ pageSize: 50, maxPages: 100 }, 2000],
  ])('reads the declared post budget or legacy page product: %j', (limits, expected) => {
    const bound = contentSourceProfileSchema(postsSchema)!.limits[0]!;
    expect(profileLimitValue(bound, limits)).toBe(expected);
  });

  it('preserves a one-post test bound and saves only the new post limit', async () => {
    const publisher = { name: 'Teplo Fest', handle: 'teplofest' };
    const pipeline = {
      ...existing,
      scope: { ...existing.scope, url: 'https://www.instagram.com/teplofest/' },
      limits: { pageSize: 1, maxPages: 1 },
    };
    const { wrapper, writes } = mountProfiles([pipeline], { publisher, surface: 'pipelines' });
    await flushPromises();
    const form = wrapper.get('form[aria-label="Profile limits"]');
    const input = form.get('input[type="number"]');
    expect((input.element as HTMLInputElement).value).toBe('1');
    expect(input.attributes()).toMatchObject({ min: '1', max: '2000', step: '1' });
    for (const value of ['', '0', '2001', '1.5']) {
      await input.setValue(value);
      await form.trigger('submit');
      await flushPromises();
    }
    expect(writes).toEqual([]);
    await input.setValue('75');
    await form.trigger('submit');
    await flushPromises();
    expect(writes).toHaveLength(1);
    expect(writes[0]?.body.limits).toEqual({ maxItems: 75 });
  });

  it('rejects unsupported legacy limit conversion metadata', () => {
    expect(
      contentSourceProfileSchema({
        ...postsSchema,
        limits: { maxItems: { ...postsSchema.limits.maxItems, legacyProduct: [{ key: 'unknown', default: 25 }] } },
      }),
    ).toBeUndefined();
  });

  it('does not capture a mismatched profile under a fixed publisher source', async () => {
    const { wrapper, writes } = mountProfiles([existing], {
      publisher: { name: 'Teplo Store', handle: 'teplostore_2022' },
      surface: 'pipelines',
    });
    await flushPromises();
    const capture = wrapper.get('[aria-label="Capture Saved publisher now"]');
    expect((capture.element as HTMLButtonElement).disabled).toBe(true);
    await capture.trigger('click');
    expect(writes).toEqual([]);
  });

  it('resets unsaved bounds and free URL drafts when switching publisher sources', async () => {
    const draft = shallowRef({ contentSourceId: 'legacy', schema: contentSourceProfileSchema(schema)! });
    const wrapper = mount(ScfdConsoleProvider, {
      props: { isOperator: true },
      slots: { default: () => h(ContentSourceProfileForm, draft.value) },
    });
    wrappers.push(wrapper);
    await wrapper.get('input[type="url"]').setValue('https://www.instagram.com/another/');
    for (const handle of ['teplofest', 'teplostore_2022']) {
      const numbers = wrapper.findAll('input[type="number"]');
      await numbers[0]!.setValue('7');
      await numbers[1]!.setValue('2');
      draft.value = {
        contentSourceId: handle,
        schema: contentSourceProfileSchema({
          ...schema,
          properties: { url: { ...schema.properties.url, const: `https://www.instagram.com/${handle}/` } },
        })!,
      };
      await flushPromises();
      expect(wrapper.find('input[type="url"]').exists()).toBe(false);
      expect(wrapper.findAll('input[type="number"]').map((field) => (field.element as HTMLInputElement).value)).toEqual(
        ['25', '4'],
      );
      expect(wrapper.text()).toContain(`https://www.instagram.com/${handle}/`);
    }
    draft.value = { contentSourceId: 'another-legacy', schema: contentSourceProfileSchema(schema)! };
    await flushPromises();
    expect((wrapper.get('input[type="url"]').element as HTMLInputElement).value).toBe('');
  });

  it('draws the URL and every bound with the SDK text input, each named by its label and described by its hint', async () => {
    const { wrapper } = mountProfiles();
    await flushPromises();
    const form = wrapper.get('form[aria-label="Add profile"]');
    const inputs: VueWrapper[] = form.findAllComponents(TextInput);
    expect(inputs.map((input) => input.attributes('type'))).toEqual(['url', 'number', 'number']);
    for (const input of inputs) {
      const id = input.attributes('id')!;
      expect(form.get(`label[for="${id}"]`).text()).not.toBe('');
      expect(form.find(`#${CSS.escape(input.attributes('aria-describedby')!)}`).exists()).toBe(true);
    }
    expect(form.get('label[for="' + inputs[0]!.attributes('id') + '"]').text()).toBe('Publisher profile URL');
  });

  it('gives the SDK text input a bound as text and saves the number it holds, typed as text or as a number', async () => {
    const { wrapper, writes } = mountProfiles([existing]);
    await flushPromises();
    const form = wrapper.get('form[aria-label="Profile limits"]');
    const [size, pages]: VueWrapper[] = form.findAllComponents(TextInput);
    expect([size!, pages!].map((input) => (input.props() as { modelValue: unknown }).modelValue)).toEqual(['25', '4']);
    size!.vm.$emit('update:modelValue', 10);
    pages!.vm.$emit('update:modelValue', '2');
    await form.trigger('submit');
    await flushPromises();
    expect(writes).toMatchObject([{ body: { limits: { pageSize: 10, maxPages: 2 } } }]);
  });

  it('sits flat in the Settings Profiles panel and is its own content card on Pipelines', async () => {
    const cardsAround = (wrapper: ReturnType<typeof mount>) =>
      wrapper
        .findAllComponents(Card)
        .filter((card) => card.findAll('h2, h3').some((heading) => heading.text() === 'Capture'));

    const settings = mountProfiles([existing]);
    await flushPromises();
    const panels = cardsAround(settings.wrapper);
    // One card only, the Profiles panel itself: no card nests in a card.
    expect(panels).toHaveLength(1);
    expect(panels[0]!.attributes('aria-label')).toBe('Profiles');
    expect(panels[0]!.props('padding')).toBe('xl');

    const publisher = { name: 'Teplo Fest', handle: 'teplofest' };
    const pipeline = { ...existing, scope: { ...existing.scope, url: 'https://www.instagram.com/teplofest/' } };
    const pipelines = mountProfiles([pipeline], { publisher, surface: 'pipelines' });
    await flushPromises();
    const own = cardsAround(pipelines.wrapper);
    expect(own).toHaveLength(1);
    expect(own[0]!.props()).toMatchObject({ padding: 'xl', radius: '2xl' });
    expect(own[0]!.classes()).not.toEqual(expect.arrayContaining(['p-4', 'sm:p-5']));
  });
});
