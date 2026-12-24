// @vitest-environment node
import { describe, expect, it } from 'vitest';
import config from '../vite.config';

describe('dev server', () => {
  it('forwards the hubs to the API with their web sockets, as it forwards the API', async () => {
    const resolved = await (typeof config === 'function' ? config({ command: 'serve', mode: 'http' }) : config);
    const proxy = resolved.server!.proxy!;

    expect(proxy['/hubs']).toEqual({ ...(proxy['/api'] as object), ws: true });
  });
});
