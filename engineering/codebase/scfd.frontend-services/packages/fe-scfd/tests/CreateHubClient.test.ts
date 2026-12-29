import { flushPromises } from '@vue/test-utils';
import { ConnectionState } from '@wod-sdk-beta/fe/foundation/net';
import { BackoffStrategy, JitterStrategy } from '@wod-sdk-beta/fe/foundation/resilience';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createHubClient, type HubClientOptions } from '../src/to-extract/foundation/net/signalr/CreateHubClient';

/** A hub client over a scripted SignalR connection. */

const hub = vi.hoisted(() => ({
  url: '',
  options: {} as unknown,
  /** How each `start` ends, in order; an empty list starts at once. */
  starts: [] as (() => Promise<void>)[],
  started: 0,
  stopped: 0,
  handlers: new Map<string, (...args: unknown[]) => void>(),
  close: (() => {}) as (error?: Error) => void,
}));

vi.mock('@microsoft/signalr', () => ({
  HttpTransportType: { WebSockets: 1 },
  LogLevel: { None: 6 },
  HubConnectionBuilder: class {
    withUrl(url: string, options: unknown) {
      Object.assign(hub, { url, options });
      return this;
    }
    configureLogging() {
      return this;
    }
    build() {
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

const { Open, Reconnecting, Closed } = ConnectionState;
const refused = () => Promise.reject(new Error('Refused'));

beforeEach(() => {
  Object.assign(hub, { url: '', options: undefined, starts: [], started: 0, stopped: 0 });
  hub.handlers.clear();
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'] });
});
afterEach(() => vi.useRealTimers());

async function settle() {
  await vi.dynamicImportSettled();
  await flushPromises();
}
async function wait(ms: number) {
  await vi.advanceTimersByTimeAsync(ms);
  await settle();
}

/** Opens a hub whose waits are a second, two, four and so on. */
async function open(options: HubClientOptions = {}) {
  const states: ConnectionState[] = [];
  const onError = vi.fn();
  const client = createHubClient('/hubs/news', {
    retry: {
      maxRetries: Infinity,
      backoff: BackoffStrategy.Exponential,
      baseDelayMs: 1000,
      maxDelayMs: 60_000,
      jitter: JitterStrategy.None,
    },
    onStateChange: (state) => states.push(state),
    onError,
    ...options,
  });
  await settle();
  return { client, states, onError, errors: () => onError.mock.calls.map(([error]) => (error as Error).message) };
}

describe('a hub client', () => {
  it('opens the hub with the connection it is given, and with none by default', async () => {
    await open();
    expect([hub.url, hub.options]).toEqual(['/hubs/news', {}]);
    await open({ connection: ({ HttpTransportType }) => ({ transport: HttpTransportType.WebSockets }) });
    expect(hub.options).toEqual({ transport: 1 });
  });

  it('hands each message to its handler, and reports one that throws', async () => {
    const onNews = vi.fn<(id: string, count: number) => void>();
    const { errors } = await open({
      handlers: {
        news: onNews,
        broken: () => {
          throw new Error('Not read');
        },
      },
    });
    hub.handlers.get('news')!('a', 2);
    hub.handlers.get('broken')!();
    expect(onNews).toHaveBeenCalledExactlyOnceWith('a', 2);
    expect(errors()).toEqual(['Not read']);
  });

  it('tries a refused start and a lost connection again, and says how far it is', async () => {
    hub.starts = [refused];
    const { client, states, errors } = await open();
    expect(states).toEqual([Reconnecting]);
    await wait(1000);
    expect(client.state).toBe(Open);

    hub.close(new Error('Lost'));
    expect(client.state).toBe(Reconnecting);
    // It had held for no time, so the waits go on growing.
    await wait(1999);
    expect(hub.started).toBe(2);
    await wait(1);
    expect(states).toEqual([Reconnecting, Open, Reconnecting, Open]);
    expect(errors()).toEqual(['Refused', 'Lost']);
  });

  it('starts the waits over once a connection held as long as it is told', async () => {
    hub.starts = [refused, refused];
    const { client } = await open({ steadyMs: 5000 });
    await wait(3000);
    expect(client.state).toBe(Open);
    await wait(5000);
    hub.close();
    await wait(1000);
    expect(client.state).toBe(Open);
  });

  it('gives up where it may not reconnect', async () => {
    const { client, states } = await open({ retry: false });
    hub.close();
    await wait(120_000);
    expect([client.state, hub.started]).toEqual([Closed, 1]);
    expect(states).toEqual([Open, Closed]);
  });

  it('hands on nothing and tries nothing after it was closed', async () => {
    const onNews = vi.fn();
    const { client, states, onError } = await open({ handlers: { news: onNews } });
    client.close();
    client.close();
    hub.handlers.get('news')!('late');
    hub.close(new Error('Lost'));
    await wait(120_000);
    expect([hub.started, hub.stopped]).toEqual([1, 1]);
    expect(states).toEqual([Open, Closed]);
    expect(onNews).not.toHaveBeenCalled();
    expect(onError).not.toHaveBeenCalled();
  });

  it('keeps trying when the one it tells of its state throws', async () => {
    hub.starts = [refused];
    const { client } = await open({
      onStateChange: () => {
        throw new Error('Not drawn');
      },
    });
    await wait(1000);
    expect(client.state).toBe(Open);
  });
});
