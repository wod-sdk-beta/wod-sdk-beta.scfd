import { DOMWrapper, flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { defineComponent, h } from 'vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import PostPublishersDialog from '../src/admin/scfdConsole/PostPublishersDialog.vue';
import PostSourceSettingsTab from '../src/admin/scfdConsole/PostSourceSettingsTab.vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { PostPublisherDraft, PostPublisherModel, PostSourceOverviewModel } from '../src/contracts';
import { createScfdClient } from '../src/kit';

const declared = {
  description: null,
  isDeclared: true,
  createdAt: '2026-11-10T08:00:00Z',
  updatedAt: '2026-11-10T08:00:00Z',
};
const teplo: PostPublisherModel = { id: 'publisher-teplo', key: 'teplo', name: 'Teplo', ...declared };
const source: PostSourceOverviewModel = {
  postSourceId: 'source-1',
  name: 'Bakery site',
  handle: 'bakery.example',
  family: 'site',
  state: 'healthy',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'bakery.example', minDelayMs: 5000, consecutiveFailures: 0 },
};

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  document.body.innerHTML = '';
});

/** A pool holding Teplo whose declare route answers a taken key or name with its holder, as the service does. */
function pool() {
  const publishers: PostPublisherModel[] = [teplo];
  const declarations: PostPublisherDraft[] = [];
  const filed: unknown[] = [];
  const client = createScfdClient({
    fetch: async (input, init) => {
      const path = new URL(String(input), 'https://console.example').pathname;
      const method = init?.method ?? 'GET';
      if (path === '/api/post-publishers') {
        if (method === 'GET') return Response.json({ data: publishers });
        const draft = JSON.parse(String(init?.body)) as PostPublisherDraft;
        declarations.push(draft);
        const holder =
          publishers.find((publisher) => publisher.key === draft.key) ??
          publishers.find((publisher) => publisher.name.toLowerCase() === draft.name.toLowerCase());
        if (holder) return Response.json({ data: holder });
        const row = { id: `publisher-${draft.key}`, ...draft, ...declared };
        publishers.push(row);
        return Response.json({ data: row });
      }
      if (path === '/api/post-sources/source-1' && method === 'PUT') {
        filed.push(JSON.parse(String(init?.body)));
        return Response.json({ data: { id: 'source-1', handle: 'bakery.example' } });
      }
      return Response.json({ data: [] });
    },
  });
  return { client, declarations, filed };
}

/** Mounts both New publisher forms in one connected session; the dialog is teleported to `<body>`. */
async function mountForms() {
  const server = pool();
  let session!: ScfdConsole;
  const Host = defineComponent({
    setup: () => () =>
      h(
        ScfdConsoleProvider,
        { client: server.client },
        {
          default: (slot: { session: ScfdConsole }) => {
            session = slot.session;
            return session.connected.value
              ? [h(PostPublishersDialog, { open: true }), h(PostSourceSettingsTab, { source })]
              : [];
          },
        },
      ),
  });
  const wrapper = mount(Host, { attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  const body = new DOMWrapper(document.body);
  const dialog = body.get('[role="dialog"] form[aria-label="New publisher"]');
  const [dialogName, dialogKey] = dialog.findAll('input');
  const settings = wrapper.get('form[aria-label="New publisher"]');
  return {
    ...server,
    session: () => session,
    forms: [
      { form: dialog, name: dialogName!, key: dialogKey! },
      {
        form: settings,
        name: settings.get('[aria-label="New publisher name"]'),
        key: settings.get('[aria-label="New publisher key"]'),
      },
    ] as const,
  };
}

type Form = Awaited<ReturnType<typeof mountForms>>['forms'][number];

const valueOf = (input: Form['key']) => (input.element as HTMLInputElement).value;
const isBlocked = ({ form }: Form) => form.get('button[type="submit"]').attributes('disabled') !== undefined;

async function submit({ form, name, key }: Form, typedName: string, typedKey: string) {
  await name.setValue(typedName);
  await key.setValue(typedKey);
  await form.trigger('submit');
  await flushPromises();
}

describe('New publisher forms', () => {
  it('require a typed key, empty at first and not derived from the name', async () => {
    const { forms, declarations } = await mountForms();
    for (const form of forms) {
      await form.name.setValue('Afisha Media');
      expect(valueOf(form.key)).toBe('');
      expect(form.key.attributes('required')).toBeDefined();
      expect(isBlocked(form)).toBe(false);

      // A click runs the browser's own check, which reports the empty field instead of submitting.
      let asked = 0;
      form.key.element.addEventListener('invalid', () => (asked += 1));
      (form.form.get('button[type="submit"]').element as HTMLButtonElement).click();
      expect(asked).toBe(1);

      // A submit that skips that check creates nothing either.
      await form.form.trigger('submit');
      await flushPromises();
    }
    expect(declarations).toEqual([]);
  });

  it('require a typed name on both forms', async () => {
    const { forms, declarations } = await mountForms();
    for (const form of forms) {
      expect(form.name.attributes('required')).toBeDefined();
      await submit(form, '', 'afisha_media');
    }
    expect(declarations).toEqual([]);
  });

  it.each([
    ['Afisha', 'lowercase'],
    ['afisha-media', 'lowercase'],
    ['afisha__media', 'single underscores'],
    ['_afisha', 'single underscores'],
    ['a'.repeat(65), 'at most 64 characters'],
  ])('refuse the key %s inline and send nothing', async (typed, reason) => {
    const { forms, declarations } = await mountForms();
    for (const form of forms) {
      await submit(form, 'Afisha Media', typed);
      expect(form.form.element.textContent).toContain(reason);
      expect(form.key.attributes('aria-invalid')).toBe('true');
      expect(isBlocked(form)).toBe(false);
    }
    expect(declarations).toEqual([]);
  });

  it('declare a new publisher under the typed key and report it created', async () => {
    const { forms, declarations, filed, session } = await mountForms();
    const [dialog, settings] = forms;

    await submit(dialog, ' Afisha Media ', 'afisha_media');
    expect(declarations).toEqual([{ key: 'afisha_media', name: 'Afisha Media', description: null }]);
    expect(session().notice.value).toBe('Publisher Afisha Media created.');
    expect(dialog.form.find('[role="status"]').exists()).toBe(false);
    expect(valueOf(dialog.name)).toBe('');
    expect(valueOf(dialog.key)).toBe('');

    await submit(settings, 'Anons', 'a'.repeat(64));
    expect(declarations[1]).toEqual({ key: 'a'.repeat(64), name: 'Anons', description: null });
    expect(filed).toEqual([{ postPublisherId: `publisher-${'a'.repeat(64)}` }]);
    expect(settings.form.find('[role="status"]').exists()).toBe(false);
    expect(valueOf(settings.key)).toBe('');
  });

  it('say which publisher holds a taken key, not that one was created, and keep the typed draft', async () => {
    const { forms, session } = await mountForms();
    const [dialog] = forms;

    await submit(dialog, 'Teplo Bakery', 'teplo');
    expect(dialog.form.get('[role="status"]').text()).toBe(
      'No publisher was created: Teplo (key teplo) already exists.',
    );
    expect(session().notice.value).toBeNull();
    expect(valueOf(dialog.name)).toBe('Teplo Bakery');
    expect(valueOf(dialog.key)).toBe('teplo');

    await dialog.key.setValue('teplo_bakery');
    expect(dialog.form.find('[role="status"]').exists()).toBe(false);
  });

  it('say the same when the name is the taken one', async () => {
    const { forms } = await mountForms();
    const [dialog] = forms;

    await submit(dialog, 'teplo', 'another_key');
    expect(dialog.form.get('[role="status"]').text()).toBe(
      'No publisher was created: Teplo (key teplo) already exists.',
    );
  });

  it('file the source under the publisher holding a taken key and say so on Settings', async () => {
    const { forms, filed } = await mountForms();
    const [, settings] = forms;

    await submit(settings, 'Teplo Bakery', 'teplo');
    expect(filed).toEqual([{ postPublisherId: 'publisher-teplo' }]);
    expect(settings.form.get('[role="status"]').text()).toBe(
      'No publisher was created: Teplo (key teplo) already exists. This source is filed under it.',
    );

    await settings.name.setValue('Another');
    expect(settings.form.find('[role="status"]').exists()).toBe(false);
  });
});
