import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import ContentSourceImagePolicyPanel from '../src/admin/scfdConsole/ContentSourceImagePolicyPanel.vue';
import type {
  ContentSourceImagePolicyModel,
  ContentSourceImagePreset,
} from '../src/contracts/ContentSourceImagePolicyModel';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
const getContentSourceImagePolicy = vi.fn();
const saveContentSourceImagePolicy = vi.fn();

beforeEach(() => {
  getContentSourceImagePolicy.mockReset();
  saveContentSourceImagePolicy.mockReset();
  getContentSourceImagePolicy.mockResolvedValue(
    ResultExtensions.ok({ postPresets: ['s1', 's3'], hasFilesConfigured: true }),
  );
  saveContentSourceImagePolicy.mockImplementation(async (postPresets: readonly ContentSourceImagePreset[]) =>
    ResultExtensions.ok<ContentSourceImagePolicyModel>({ postPresets, hasFilesConfigured: true }),
  );
  session = {
    client: shallowRef({ getContentSourceImagePolicy, saveContentSourceImagePolicy }),
    canOperate: ref(true),
    can: () => true,
  } as unknown as ScfdConsole;
});

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

async function mountPanel() {
  const wrapper = mount(ContentSourceImagePolicyPanel);
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

describe('media sizes', () => {
  it('names each size in words on an outlined tile, its preset code beside the words as small muted text', async () => {
    const wrapper = await mountPanel();
    const group = wrapper.get('[role="group"][aria-label="Post image sizes"]');
    const tiles = group.findAll('button[data-tile]');
    expect(tiles.map((tile) => tile.get('[data-tile-label]').text())).toEqual([
      'thumbnail',
      'small card',
      'card',
      'wide card',
      'detail',
    ]);
    expect(tiles.map((tile) => tile.get('[data-tile-code]').text())).toEqual(['s1', 's2', 's3', 's4', 's5']);
    expect(tiles.every((tile) => tile.get('[data-tile-code]').classes().includes('text-muted-foreground'))).toBe(true);
    expect(tiles.map((tile) => tile.attributes('aria-pressed'))).toEqual(['true', 'false', 'true', 'false', 'false']);
    expect(group.attributes('data-columns')).toBe('2');
    expect(wrapper.find('input[type="checkbox"]').exists()).toBe(false);
  });

  it('saves the sizes turned on, in the order the list names them', async () => {
    const wrapper = await mountPanel();
    const save = wrapper.get('button[type="submit"]');
    expect(save.attributes('disabled')).toBeDefined();
    await wrapper.get('button[data-tile="s5"]').trigger('click');
    await wrapper.get('button[data-tile="s2"]').trigger('click');
    await wrapper.get('button[data-tile="s1"]').trigger('click');
    expect(wrapper.get('button[data-tile="s2"]').attributes('aria-pressed')).toBe('true');
    expect(wrapper.get('button[data-tile="s1"]').attributes('aria-pressed')).toBe('false');
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    expect(saveContentSourceImagePolicy).toHaveBeenCalledExactlyOnceWith(['s2', 's3', 's5'], expect.anything());
    expect(wrapper.text()).toContain('Saved for newly collected posts.');
  });

  it('offers Retry after a failed load and shows the sizes once it succeeds', async () => {
    getContentSourceImagePolicy.mockResolvedValueOnce(ResultExtensions.fail(ApiFailureFactory.create('transport')));
    const wrapper = await mountPanel();
    expect(wrapper.get('[role="alert"]').text()).not.toBe('');
    expect(wrapper.find('[role="group"]').exists()).toBe(false);
    const retry = wrapper.findAll('button').find((button) => button.text() === 'Retry')!;
    await retry.trigger('click');
    await flushPromises();
    expect(getContentSourceImagePolicy).toHaveBeenCalledTimes(2);
    expect(wrapper.find('[role="alert"]').exists()).toBe(false);
    expect(wrapper.findAll('button[data-tile]')).toHaveLength(5);
  });

  it('offers no Retry when a save fails, since Save sizes is the retry', async () => {
    saveContentSourceImagePolicy.mockResolvedValueOnce(ResultExtensions.fail(ApiFailureFactory.create('protocol')));
    const wrapper = await mountPanel();
    await wrapper.get('button[data-tile="s2"]').trigger('click');
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).not.toBe('');
    expect(wrapper.findAll('button').some((button) => button.text() === 'Retry')).toBe(false);
  });

  it('ends a save that gets no answer, says the result is unknown and reads the stored sizes', async () => {
    const clocks: AbortController[] = [];
    const timeout = vi.spyOn(AbortSignal, 'timeout').mockImplementation(() => {
      clocks.push(new AbortController());
      return clocks.at(-1)!.signal;
    });
    saveContentSourceImagePolicy.mockImplementation(
      (_presets: readonly ContentSourceImagePreset[], signal: AbortSignal) =>
        new Promise((resolve) =>
          signal.addEventListener('abort', () => resolve(ResultExtensions.fail(ApiFailureFactory.create('cancelled')))),
        ),
    );
    const wrapper = await mountPanel();
    await wrapper.get('button[data-tile="s2"]').trigger('click');
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    getContentSourceImagePolicy.mockResolvedValueOnce(
      ResultExtensions.ok({ postPresets: ['s1', 's2', 's3'], hasFilesConfigured: true }),
    );
    clocks.at(-1)!.abort(new DOMException('Timed out', 'TimeoutError'));
    await flushPromises();
    timeout.mockRestore();

    expect(wrapper.get('[role="alert"]').text()).toContain('the result is unknown');
    expect(getContentSourceImagePolicy).toHaveBeenCalledTimes(2);
    // The save had landed, so what is on screen matches and nothing is left to save.
    expect(wrapper.get('button[type="submit"]').attributes('disabled')).toBeDefined();
  });

  it.each([
    ['a dropped connection', ApiFailureFactory.create('transport')],
    ['a 502', ApiFailureFactory.create('http', { status: 502, headers: new Headers() })],
    ['a 504', ApiFailureFactory.create('http', { status: 504, headers: new Headers() })],
  ])('says the result of a save is unknown after %s, and reads the stored sizes', async (_after, lost) => {
    saveContentSourceImagePolicy.mockResolvedValueOnce(ResultExtensions.fail(lost));
    const wrapper = await mountPanel();
    await wrapper.get('button[data-tile="s2"]').trigger('click');
    await wrapper.get('form').trigger('submit');
    await flushPromises();

    expect(wrapper.get('[role="alert"]').text()).toContain('the result is unknown');
    expect(getContentSourceImagePolicy).toHaveBeenCalledTimes(2);
  });

  it('takes no second save until the stored sizes are read after a save without an answer', async () => {
    let answer!: (stored: unknown) => void;
    const lost = ApiFailureFactory.create('http', { status: 502, headers: new Headers() });
    const wrapper = await mountPanel();
    const save = () => wrapper.get('button[type="submit"]').attributes('disabled');
    saveContentSourceImagePolicy.mockResolvedValueOnce(ResultExtensions.fail(lost));
    getContentSourceImagePolicy.mockImplementationOnce(() => new Promise((resolve) => (answer = resolve)));
    await wrapper.get('button[data-tile="s2"]').trigger('click');
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    expect(save()).toBeDefined();
    await wrapper.get('form').trigger('submit');
    await flushPromises();
    expect(saveContentSourceImagePolicy).toHaveBeenCalledOnce();

    answer(ResultExtensions.ok({ postPresets: ['s1', 's3'], hasFilesConfigured: true }));
    await flushPromises();
    expect(save()).toBeUndefined();
    expect(wrapper.get('button[data-tile="s2"]').attributes('aria-pressed')).toBe('true');
  });

  it('pads its card through the SDK content step', async () => {
    const wrapper = await mountPanel();
    const card = wrapper.getComponent(Card);
    expect(card.props('padding')).toBe('xl');
    expect(String(card.vm.$attrs.class)).not.toMatch(/(^|\s)p[xyts]?-\d/);
  });
});
