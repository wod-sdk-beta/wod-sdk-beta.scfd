import { flushPromises } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ScfdHubConstants } from '../src/contracts';
import { createScfdClient, type RunFeedClient } from '../src/kit';

/** The hub's run feed over a scripted SignalR connection. */

const hub = vi.hoisted(() => ({
  url: '',
  options: {} as Record<string, unknown>,
  /** How each `start` ends, in order; an empty list starts at once. */
  starts: [] as (() => Promise<void>)[],
  started: 0,
  stopped: 0,
  built: 0,
  handlers: new Map<string, (message?: unknown) => void>(),
  close: () => {},
}));

vi.mock('@microsoft/signalr', () => ({
  HttpTransportType: { WebSockets: 1, LongPolling: 4 },
  LogLevel: { None: 6 },
  HubConnectionBuilder: class {
    withUrl(url: string, options: Record<string, unknown>) {
      hub.url = url;
      hub.options = options;
      return this;
    }
    configureLogging() {
      return this;
    }
    build() {
      hub.built++;
      return {
        on: (name: string, handler: () => void) => hub.handlers.set(name, handler),
        onclose: (handler: () => void) => (hub.close = handler),
        start: () => {
          hub.started++;
          return hub.starts.shift()?.() ?? Promise.resolve();
        },
        stop: async () => void hub.stopped++,
      };
    }
  },
}));

const refused = () => Promise.reject(new Error('Refused'));

beforeEach(() => {
  Object.assign(hub, { url: '', options: {}, starts: [], started: 0, stopped: 0, built: 0 });
  hub.handlers.clear();
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'] });
  // The least wait of each step, so the growth shows without its spread.
  vi.spyOn(Math, 'random').mockReturnValue(0);
});
afterEach(() => vi.useRealTimers());

/** Loads the client library, then lets the connection answer. */
async function settle() {
  await vi.dynamicImportSettled();
  await flushPromises();
}

async function follow(feed: RunFeedClient) {
  const listener = { onRunChanged: vi.fn(), onResync: vi.fn(), onConnectionChanged: vi.fn() };
  const unsubscribe = feed.subscribe(listener);
  await settle();
  return { listener, unsubscribe, connections: () => listener.onConnectionChanged.mock.calls.map(([value]) => value) };
}

/** Waits out `ms` and lets what it started answer. */
async function wait(ms: number) {
  await vi.advanceTimersByTimeAsync(ms);
  await settle();
}

describe('the run feed of the hub', () => {
  it('goes over one WebSocket with the session’s cookie, and by long polling with a key', async () => {
    await follow(createScfdClient({ credentials: 'same-origin' }).runFeed!);
    expect(hub.url).toBe('/hubs/scfd');
    expect(hub.options).toEqual({ transport: 1, skipNegotiation: true, withCredentials: false });

    await follow(createScfdClient({ baseUrl: 'https://scfd.example.test/', apiKey: 'hv_test' }).runFeed!);
    expect(hub.url).toBe('https://scfd.example.test/hubs/scfd');
    expect(hub.options).toEqual({ transport: 4, headers: { 'X-Api-Key': 'hv_test' }, withCredentials: false });
  });

  it('hands on each change and each resync', async () => {
    const { listener, connections } = await follow(createScfdClient().runFeed!);
    const message = { runId: 'r1', pipelineId: 'p1', contentSourceId: 's1', status: 'running' };
    hub.handlers.get(ScfdHubConstants.runChanged)!(message);
    hub.handlers.get(ScfdHubConstants.runsResync)!();

    expect(connections()).toEqual([true]);
    expect(listener.onRunChanged).toHaveBeenCalledExactlyOnceWith(message);
    expect(listener.onResync).toHaveBeenCalledOnce();
  });

  it('tries again with growing waits, from the first one after it was connected', async () => {
    hub.starts = [refused, refused, refused];
    const { connections } = await follow(createScfdClient().runFeed!);
    expect(connections()).toEqual([]);

    const waits: number[] = [];
    for (let ms = 0; hub.started < 4; ms += 100) {
      const before = hub.started;
      await wait(100);
      if (hub.started > before) waits.push(ms + 100);
    }
    expect(waits).toEqual([500, 1500, 3500]);
    expect(connections()).toEqual([true]);

    await wait(60_000);
    hub.close();
    expect(connections()).toEqual([true, false]);
    await wait(500);
    expect(connections()).toEqual([true, false, true]);
    expect(hub.built).toBe(1);
  });

  it('waits longer each time for a hub that drops every connection it opens', async () => {
    const { connections } = await follow(createScfdClient().runFeed!);
    const waits: number[] = [];
    for (let turn = 0; turn < 4; turn++) {
      hub.close();
      const { started } = hub;
      for (let ms = 100; hub.started === started; ms += 100) {
        await wait(100);
        if (hub.started > started) waits.push(ms);
      }
    }
    expect(waits).toEqual([500, 1000, 2000, 4000]);
    expect(connections().at(-1)).toBe(true);
  });

  it('ends with its subscription, whether connected, waiting to try again or still opening', async () => {
    const connected = await follow(createScfdClient().runFeed!);
    connected.unsubscribe();
    hub.close();
    expect(connected.connections()).toEqual([true]);
    expect(hub.stopped).toBe(1);

    hub.starts = [refused];
    const waiting = await follow(createScfdClient().runFeed!);
    waiting.unsubscribe();
    const { started } = hub;
    await wait(120_000);
    expect(hub.started).toBe(started);

    let open!: () => void;
    hub.starts = [() => new Promise<void>((resolve) => (open = resolve))];
    const opening = await follow(createScfdClient().runFeed!);
    opening.unsubscribe();
    const { stopped } = hub;
    open();
    await settle();
    expect(opening.connections()).toEqual([]);
    expect(hub.stopped).toBeGreaterThan(stopped);
  });

  it('is left out of a client with its own fetch, unless one is given', () => {
    const fetch = vi.fn();
    const runFeed = { subscribe: vi.fn() };
    expect(createScfdClient({ fetch }).runFeed).toBeUndefined();
    expect(createScfdClient({ fetch, runFeed }).runFeed).toBe(runFeed);
  });
});
