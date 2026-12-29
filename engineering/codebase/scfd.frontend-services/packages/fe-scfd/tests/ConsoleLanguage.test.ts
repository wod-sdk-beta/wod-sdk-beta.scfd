import { flushPromises, mount } from '@vue/test-utils';
import { createFeedbackBus } from '@wod-sdk-beta/fe/feedback';
import { useLocale } from '@wod-sdk-beta/fe/foundation/i18n';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, effectScope, h } from 'vue';
import AccessPanel from '../src/admin/scfdConsole/AccessPanel.vue';
import {
  consoleLanguage,
  ConsoleLanguage,
  needTexts,
  showConsoleLanguage,
} from '../src/admin/scfdConsole/ConsoleLanguage';
import { whenOf } from '../src/admin/scfdConsole/DateWords';
import { failureText } from '../src/admin/scfdConsole/FailureText';
import { createHostLanguage } from '../src/admin/scfdConsole/HostLanguage';
import { WorkLabels } from '../src/admin/scfdConsole/PipelineActivity';
import { distinctReasonWords, statusWords } from '../src/admin/scfdConsole/RunWords';
import { useScfdConsole, type ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import { RunReasonType, RunStatus } from '../src/contracts';
import { createRegistryClient, createScfdClient } from '../src/kit';

const SdkWord = defineComponent({
  setup() {
    const { t, locale } = useLocale();
    return () => h('i', `${t('DataRegion.retry', undefined, 'Retry')} ${locale.value}`);
  },
});

const mountConsole = (language?: ConsoleLanguage, feedback = createFeedbackBus()) =>
  mount(ScfdConsoleProvider, {
    props: { ...(language ? { language } : {}), feedback, permissions: ['posts:read'], isOperator: true },
    slots: { default: () => [h(AccessPanel), h(SdkWord)] },
  });

afterEach(() => showConsoleLanguage(ConsoleLanguage.English));

describe('the language of the console', () => {
  it('is English for a host that says nothing, with the host’s own locale', () => {
    const wrapper = mountConsole();
    expect(wrapper.get('h2').text()).toBe('This session');
    expect(wrapper.get('i').text()).toBe('Retry en-US');
    wrapper.unmount();
  });

  it('changes a mounted panel, the SDK’s words and the words of plain functions', async () => {
    const wrapper = mountConsole();
    await wrapper.setProps({ language: 'ru' });
    await vi.dynamicImportSettled();
    await vi.waitFor(() => expect(consoleLanguage()).toBe('ru'));
    await flushPromises();
    expect(wrapper.get('h2').text()).toBe('Текущий сеанс');
    expect(wrapper.text()).toContain('Чтение собранных публикаций');
    expect(wrapper.get('i').text()).toBe('Повторить ru-RU');
    expect(statusWords('queued')).toBe('в очереди');
    expect(whenOf('2026-11-13T09:05:00', new Date('2026-11-13T12:00:00'))).toBe('сегодня, 09:05');
    expect(WorkLabels.capture).toBe('Полный сбор');
    expect(failureText(ApiFailureFactory.create('timeout'))).toBe('Сервер не ответил вовремя.');
    await wrapper.setProps({ language: 'uz' });
    await vi.dynamicImportSettled();
    await vi.waitFor(() => expect(wrapper.get('h2').text()).toBe('Joriy seans'));
    wrapper.unmount();
  });

  it('is sent with every request, as it is at that moment', async () => {
    const fetch = vi.fn(async () => new Response('[]', { headers: { 'content-type': 'application/json' } }));
    const client = createRegistryClient({ fetch, language: consoleLanguage });
    await client.listPipelines();
    await showConsoleLanguage('uz');
    await client.listPipelines();
    const sent = (fetch.mock.calls as unknown as [string, RequestInit][]).map(([, init]) =>
      new Headers(init.headers).get('Accept-Language'),
    );
    expect(sent).toEqual(['en', 'uz']);
  });

  it('says the last failure in the language on the screen', async () => {
    let session!: ScfdConsole;
    const fetch = async () => new Response('', { status: 503 });
    const reader = defineComponent(() => ((session = useScfdConsole()), () => null));
    const wrapper = mount(ScfdConsoleProvider, {
      props: { client: createScfdClient({ fetch, language: consoleLanguage }), connectionManaged: true },
      slots: { default: () => h(reader) },
    });
    await vi.waitFor(() => expect(session.failure.value).toBe('The operation is unavailable.'));
    await wrapper.setProps({ language: 'uz' });
    await vi.waitFor(() => expect(session.failure.value).toBe('Xizmat hozir ishlamayapti.'));
    wrapper.unmount();
  });

  it('reads the lists and the adapters again in a new language, since the server words them', async () => {
    let session!: ScfdConsole;
    const asked: string[] = [];
    const fetch = async (input: RequestInfo | URL, init?: RequestInit) => {
      asked.push(`${new Headers(init?.headers).get('Accept-Language')} ${String(input)}`);
      const path = String(input);
      if (path.endsWith('/capabilities')) return Response.json({ data: { contentSourceId: 'one', workTypes: [] } });
      return Response.json({ data: path.endsWith('/content-sources') ? [{ id: 'one', name: 'One' }] : [] });
    };
    const wrapper = mount(ScfdConsoleProvider, {
      props: {
        client: createScfdClient({ fetch: fetch as typeof globalThis.fetch, language: consoleLanguage }),
        connectionManaged: true,
        permissions: ['pipelines:read'],
        // Longer than the test, so only the language asks again.
        refreshIntervalMs: 60_000,
      },
      slots: {
        default: (slot: { session: ScfdConsole }) => {
          session = slot.session;
          return h('p');
        },
      },
    });
    session.openCapabilities('one');
    const inLanguage = (language: string) =>
      new Set(asked.filter((line) => line.startsWith(`${language} `)).map((line) => line.slice(3)));
    await vi.waitFor(() => expect([...inLanguage('en')].some((path) => path.includes('capabilities'))).toBe(true));
    await flushPromises();
    await wrapper.setProps({ language: 'ru' });
    await vi.waitFor(() => expect(inLanguage('ru')).toEqual(inLanguage('en')));
    wrapper.unmount();
  });

  it('hides a stop reason that repeats the status by its code, in every language alike', async () => {
    const pairs = Object.values(RunStatus).flatMap((status) =>
      Object.values(RunReasonType).map((reason) => [status, reason] as const),
    );
    const hidden = () => pairs.filter(([status, reason]) => distinctReasonWords(status, reason) === undefined);
    const inEnglish = hidden();
    expect(inEnglish).toContainEqual(['cancelled', 'cancelled']);
    for (const language of ['ru', 'uz'] as const) {
      await showConsoleLanguage(language);
      expect(hidden()).toEqual(inEnglish);
    }
  });

  it('opens a host app in English when the kept language is slow, and shows it once it is here', async () => {
    vi.useFakeTimers();
    const scope = effectScope();
    try {
      localStorage.setItem('app.language', JSON.stringify('ru'));
      let arrive: (texts: { hello: string }) => void = () => {};
      const language = scope.run(() =>
        createHostLanguage<{ hello: string }>({
          storageKey: 'app.language',
          texts: {
            en: { hello: 'Hello' },
            ru: () => new Promise((resolve) => (arrive = resolve)),
            uz: { hello: 'Salom' },
          },
        }),
      )!;
      const started = vi.fn();
      const starting = scope.run(() => language.start())!.then(started);
      await vi.advanceTimersByTimeAsync(2000);
      expect(started).not.toHaveBeenCalled();
      await vi.advanceTimersByTimeAsync(2000);
      expect(started).toHaveBeenCalled();
      expect(language.texts().hello).toBe('Hello');
      vi.useRealTimers();
      arrive({ hello: 'Привет' });
      await starting;
      await vi.waitFor(() => expect(language.texts().hello).toBe('Привет'));
    } finally {
      vi.useRealTimers();
      scope.stop();
      localStorage.clear();
    }
  });

  // Last: these texts stay missing for the rest of the page.
  it('keeps the shown language and says so when the next does not load', async () => {
    needTexts({ of: () => ({}), isLoaded: (language) => language === 'en', load: () => Promise.reject(new Error()) });
    const feedback = createFeedbackBus();
    const notify = vi.spyOn(feedback, 'notify');
    const wrapper = mountConsole('ru', feedback);
    await flushPromises();
    expect(wrapper.get('h2').text()).toBe('This session');
    expect(notify).toHaveBeenCalledWith(
      expect.objectContaining({ title: 'The language could not be loaded. Reload the page and try again.' }),
    );
    wrapper.unmount();
  });
});
