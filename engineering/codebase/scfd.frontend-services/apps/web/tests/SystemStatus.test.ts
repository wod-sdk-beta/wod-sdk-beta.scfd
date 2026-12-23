import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h } from 'vue';
import { useSystemStatus } from '../src/application/system/UseSystemStatus';
import { systemApi } from '../src/integration/system';

afterEach(() => vi.unstubAllGlobals());

/** Answers every request with `body`, and hands back the fetch that heard it. */
function serve(body: unknown, status = 200) {
  const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json(body, { status }));
  vi.stubGlobal('fetch', fetch);
  return fetch;
}

const running = { data: { service: 'scfd', version: '0.4.0', isLocalWorkerEnabled: false } };

describe('system status read', () => {
  const read = () => systemApi.getStatus(new AbortController().signal);

  it('reads the service, its version and whether it runs a worker', async () => {
    const fetch = serve(running);
    expect(await read()).toEqual({
      ok: true,
      value: { service: 'scfd', version: '0.4.0', isLocalWorkerEnabled: false },
    });
    expect(String(fetch.mock.calls[0]![0])).toBe('/api/system/status');
  });

  it('leaves the worker unknown where the server says nothing usable about it', async () => {
    serve({ data: { service: 'scfd', version: '0.4.0', isLocalWorkerEnabled: 'no' } });
    expect(await read()).toMatchObject({ ok: true, value: { isLocalWorkerEnabled: undefined } });
  });

  it.each([{ service: 'scfd' }, { version: '0.4.0' }, null])('fails %j as an answer it cannot read', async (data) => {
    serve({ data });
    expect(await read()).toMatchObject({ ok: false, failure: { code: 'protocol' } });
  });
});

/** Runs the hook inside a mounted component. */
function follow(enabled: boolean) {
  let followed!: ReturnType<typeof useSystemStatus>;
  const wrapper = mount(
    defineComponent({
      setup() {
        followed = useSystemStatus(enabled);
        return () => h('p');
      },
    }),
  );
  return { wrapper, followed };
}

describe('system status over a component lifetime', () => {
  it('holds the status and the release the host serves', async () => {
    serve(running);
    const { wrapper, followed } = follow(true);
    await flushPromises();
    expect(followed.status.value).toMatchObject({ service: 'scfd', isLocalWorkerEnabled: false });
    expect(followed.runningVersion.value).toBe('0.4.0');
    wrapper.unmount();
  });

  it('asks nothing where it is turned off, as in the demo', async () => {
    const fetch = serve(running);
    const { wrapper, followed } = follow(false);
    await flushPromises();
    expect(fetch).not.toHaveBeenCalled();
    expect(followed.status.value).toBeNull();
    wrapper.unmount();
  });

  it('keeps no status from a failed read, and cancels the read when the component goes', async () => {
    serve({ title: 'Down' }, 503);
    const failed = follow(true);
    await flushPromises();
    expect(failed.followed.status.value).toBeNull();
    failed.wrapper.unmount();

    const fetch = vi.fn<typeof globalThis.fetch>(() => new Promise<Response>(() => {}));
    vi.stubGlobal('fetch', fetch);
    const pending = follow(true);
    await flushPromises();
    pending.wrapper.unmount();
    expect(fetch.mock.calls[0]![1]!.signal!.aborted).toBe(true);
  });
});
