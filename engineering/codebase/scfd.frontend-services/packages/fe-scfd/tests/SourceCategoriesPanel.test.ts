import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import SourceCategoriesPanel from '../src/admin/scfdConsole/SourceCategoriesPanel.vue';
import type { ContentSourceSection } from '../src/admin/scfdConsole/ContentSourceSections';
import type { PipelineModel, ContentSourceOverviewModel, ContentSourceStatus } from '../src/contracts';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const concerts: ContentSourceSection = { url: 'https://anons.uz/concerts', label: 'Concerts' };
const theatre: ContentSourceSection = { url: 'https://anons.uz/theatre', label: 'Theatre' };
const expo: ContentSourceSection = { url: 'https://anons.uz/expo', label: 'Expo' };

/** A pipeline over `url`, its capture on or off; `stages` swaps in its FollowUp Capture stage; `paused` pauses it. */
function pipelineOf(id: string, url: string, on: boolean, stages = false, paused = false): PipelineModel {
  return {
    id,
    contentSourceId: 'anons',
    status: paused ? 'paused' : 'active',
    scope: { url },
    limits: {},
    schedules: [
      { type: 'capture', modeType: 'interval', every: 'PT6H', isEnabled: on },
      ...(stages ? [{ type: 'postFollowUpCapture', modeType: 'interval', every: 'PT1H', isEnabled: true }] : []),
    ],
  } as unknown as PipelineModel;
}

const source = {
  contentSourceId: 'anons',
  isAvailable: true,
  name: 'Anons.uz',
  contentSourceStatus: 'active',
  sections: [],
} as unknown as ContentSourceOverviewModel;

interface Setup {
  readonly pipelines?: PipelineModel[];
  readonly can?: boolean;
  readonly contentSourceStatus?: ContentSourceStatus;
  readonly result?: Promise<boolean>;
  readonly loaded?: boolean;
  /** This host has not loaded the source's package. */
  readonly unloaded?: boolean;
}

/** Mounts the panel over a session listing concerts, theatre and expo, concerts collected and theatre off. */
async function mountPanel(setup: Setup = {}) {
  const pending = ref(false);
  const pipelines = shallowRef(
    setup.pipelines ?? [
      pipelineOf('p-concerts', concerts.url, true),
      pipelineOf('p-theatre', theatre.url, false),
      pipelineOf('p-extra', 'https://anons.uz/other', true),
    ],
  );
  /** Answers a toggle as the session's mutation does: pending until the call lands. */
  const answer = () => {
    pending.value = true;
    return (setup.result ?? Promise.resolve(true)).finally(() => (pending.value = false));
  };
  session = {
    canOperate: ref(true),
    can: () => setup.can ?? true,
    pending,
    pipelines,
    pipelineState: ref('ready'),
    capabilities: shallowRef(setup.loaded === false ? {} : { anons: { workTypes: ['capture'] } }),
    capabilityErrors: shallowRef({}),
    openCapabilities: () => () => undefined,
    sectionsOf: () => (setup.loaded === false ? [] : [concerts, theatre, expo]),
    sectionLabel: (id: string) => (id === 'p-extra' ? 'Other' : id),
    canCapture: () => true,
    contentSourceOf: () => undefined,
    retryCapabilities: vi.fn(),
    setSectionCollecting: vi.fn(answer),
    setPipelineCollecting: vi.fn(answer),
    setPipelinePaused: vi.fn(answer),
  } as unknown as ScfdConsole;
  const wrapper = mount(SourceCategoriesPanel, {
    props: {
      source: {
        ...source,
        ...(setup.contentSourceStatus ? { contentSourceStatus: setup.contentSourceStatus } : {}),
        ...(setup.unloaded ? { isAvailable: false } : {}),
      },
    },
    attachTo: document.body,
  });
  wrappers.push(wrapper);
  await flushPromises();
  return { wrapper, pending };
}
const tile = (wrapper: VueWrapper, key: string) => wrapper.get(`[data-tile="${key}"]`);

describe('the Overview’s Categories panel', () => {
  it('says why a source this host has not loaded lists nothing, rather than that it has no categories', async () => {
    const { wrapper } = await mountPanel({ unloaded: true, pipelines: [], loaded: false });
    const panel = wrapper.get('section[data-overview-panel="categories"]');
    expect(panel.get('[role="status"]').text()).toContain('This host has not loaded the package');
  });

  it('lists every category the source offers, on or off, under its heading, selected meaning collected', async () => {
    const { wrapper } = await mountPanel();
    const panel = wrapper.get('section[data-overview-panel="categories"]');
    const heading = panel.get('h2');
    expect(heading.text()).toBe('Categories');
    expect(panel.attributes('aria-labelledby')).toBe(heading.attributes('id'));
    expect(panel.get('[role="group"]').attributes('aria-labelledby')).toBe(heading.attributes('id'));
    const tiles = panel.findAll('[data-tile]');
    expect(tiles.map((button) => button.text())).toEqual(['concerts', 'theatre', 'expo', 'other']);
    expect(tiles.map((button) => button.attributes('aria-pressed'))).toEqual(['true', 'false', 'false', 'true']);
    expect(panel.get('[role="group"]').attributes('data-columns')).toBe('2');
    expect(tiles.every((button) => button.attributes('disabled') === undefined)).toBe(true);
  });

  it('applies a tap at once through the Settings tab’s session calls, the tile busy until it lands', async () => {
    let land!: (saved: boolean) => void;
    const { wrapper } = await mountPanel({ result: new Promise((resolve) => (land = resolve)) });
    await tile(wrapper, theatre.url).trigger('click');
    expect(session.setSectionCollecting).toHaveBeenCalledWith('anons', theatre, true);
    const theatreTile = tile(wrapper, theatre.url);
    expect(theatreTile.attributes('aria-pressed')).toBe('true');
    expect(theatreTile.attributes('aria-busy')).toBe('true');
    // Any call pending stops every tile, as on Settings.
    expect(tile(wrapper, concerts.url).attributes('disabled')).toBeDefined();
    land(true);
    await flushPromises();
    expect(tile(wrapper, theatre.url).attributes('aria-busy')).toBeUndefined();

    await tile(wrapper, 'p-extra').trigger('click');
    expect(session.setPipelineCollecting).toHaveBeenCalledWith('p-extra', false);
  });

  it('turns the tile back when the call fails; the session reports the failure', async () => {
    const { wrapper } = await mountPanel({ result: Promise.resolve(false) });
    await tile(wrapper, concerts.url).trigger('click');
    expect(session.setSectionCollecting).toHaveBeenCalledWith('anons', concerts, false);
    await flushPromises();
    expect(tile(wrapper, concerts.url).attributes('aria-pressed')).toBe('true');
    expect(tile(wrapper, concerts.url).attributes('aria-busy')).toBeUndefined();
  });

  it('stops every tile without the right to manage sections, or while the source cannot be read', async () => {
    const viewer = await mountPanel({ can: false });
    expect(viewer.wrapper.findAll('[data-tile]').every((button) => button.attributes('disabled') !== undefined)).toBe(
      true,
    );
    await viewer.wrapper.get('[data-tile]').trigger('click');
    expect(session.setSectionCollecting).not.toHaveBeenCalled();

    const retired = await mountPanel({ contentSourceStatus: 'retired' });
    expect(retired.wrapper.findAll('[data-tile]').every((button) => button.attributes('disabled') !== undefined)).toBe(
      true,
    );
    expect(retired.wrapper.text()).toContain('This source is retired. Its reading state cannot be changed here.');
  });

  it('pauses a category its stages collect on a tap, keeping its stages', async () => {
    const { wrapper } = await mountPanel({ pipelines: [pipelineOf('p-concerts', concerts.url, false, true)] });
    const staged = tile(wrapper, concerts.url);
    expect(staged.attributes('aria-pressed')).toBe('true');
    expect(staged.attributes('disabled')).toBeUndefined();
    await staged.trigger('click');
    expect(session.setPipelinePaused).toHaveBeenCalledWith('p-concerts', true);
    expect(session.setSectionCollecting).not.toHaveBeenCalled();
  });

  it('shows a paused staged category as off and resumes it on a tap', async () => {
    const { wrapper } = await mountPanel({ pipelines: [pipelineOf('p-concerts', concerts.url, false, true, true)] });
    const staged = tile(wrapper, concerts.url);
    expect(staged.attributes('aria-pressed')).toBe('false');
    expect(staged.attributes('disabled')).toBeUndefined();
    await staged.trigger('click');
    expect(session.setPipelinePaused).toHaveBeenCalledWith('p-concerts', false);
    expect(session.setSectionCollecting).not.toHaveBeenCalled();
  });

  it('turns a staged tile back when its pause fails', async () => {
    const { wrapper } = await mountPanel({
      pipelines: [pipelineOf('p-concerts', concerts.url, false, true)],
      result: Promise.resolve(false),
    });
    await tile(wrapper, concerts.url).trigger('click');
    await flushPromises();
    expect(tile(wrapper, concerts.url).attributes('aria-pressed')).toBe('true');
    expect(tile(wrapper, concerts.url).attributes('aria-busy')).toBeUndefined();
  });

  it('says when the reader lists no categories yet', async () => {
    const reading = await mountPanel({ pipelines: [], loaded: false });
    expect(reading.wrapper.find('[data-tile]').exists()).toBe(false);
    expect(reading.wrapper.get('[role="status"]').text()).toBe('Reading this source’s categories…');
  });
});
