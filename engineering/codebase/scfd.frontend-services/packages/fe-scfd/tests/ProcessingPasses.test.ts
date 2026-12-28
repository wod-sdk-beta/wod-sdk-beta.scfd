import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { PostProcessingModel, ProcessedPassModel } from '../src/contracts';
import ProcessingPasses from '../src/admin/scfdConsole/ProcessingPasses.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const call = {
  provider: 'anthropic',
  model: 'claude-haiku-5-5',
  promptVersion: 9,
  attempt: 1,
  isPriced: true,
  inputTokens: 2380,
  outputTokens: 412,
};
const listing: ProcessedPassModel = {
  passType: 'extract-listing',
  status: 'done',
  isParked: false,
  failureCount: 0,
  inferenceId: 'final-0000',
  answer: {
    provider: 'anthropic',
    model: 'claude-haiku-5-5',
    promptVersion: 9,
    costMicroUsd: 1120,
    latencyMs: 2410,
    answeredAt: '2026-11-24T06:44:03Z',
  },
  attempts: [
    {
      ...call,
      id: 'failed-0000',
      atUtc: '2026-11-24T06:40:00Z',
      outcome: 'failed',
      errorKind: 'rateLimited',
      error: 'too many requests',
      costMicroUsd: 400,
      latencyMs: 30000,
    },
    {
      ...call,
      id: 'final-0000',
      atUtc: '2026-11-24T06:44:00Z',
      outcome: 'succeeded',
      costMicroUsd: 1120,
      latencyMs: 2410,
    },
  ],
};
const rule: ProcessedPassModel = {
  passType: 'post-tags',
  status: 'done',
  isParked: false,
  failureCount: 0,
  answer: { rule: 'section-implied@1', answeredAt: '2026-11-24T06:43:00Z' },
  attempts: [],
};
const processor: PostProcessingModel = {
  captureId: 'capture',
  contentSourceId: 'olx',
  linkId: 'link',
  runId: 'run-1234',
  processor: 'rental-terms@2:anthropic/claude-haiku-5-5:prompt-3',
  isCurrent: false,
  processedAtUtc: '2026-11-24T06:45:00Z',
  runStatus: 'completed',
  output: {
    schema: 'rental-terms@2',
    fields: [
      { key: 'deposit', label: 'Deposit', status: 'absent', claims: [{ evidence: 'Без залога.', value: null }] },
      {
        key: 'advanceRent',
        label: 'Advance rent',
        status: 'present',
        claims: [{ evidence: 'Предоплата за 3 месяца.', value: { duration: { count: 3, unit: 'month' } } }],
      },
    ],
  },
};

function show(passes: readonly ProcessedPassModel[], processors?: readonly PostProcessingModel[]) {
  session = {
    readPostProcessing: vi.fn(async () => ResultExtensions.ok(processors ?? [])),
  } as unknown as ScfdConsole;
  const wrapper = mount(ProcessingPasses, {
    props: { contentSourceId: 'olx', postId: 'post', passes },
    global: { stubs: { ConsoleLink: { template: '<a><slot /></a>' } } },
  });
  wrappers.push(wrapper);
  return wrapper;
}

describe('processing passes', () => {
  it('shows the final call of a pass with its start, duration and cost, and folds the earlier failure', async () => {
    const wrapper = show([rule, listing]);
    await flushPromises();
    const row = wrapper.get('li[data-pass="extract-listing"]');
    expect(row.get('[data-pass-brand] [data-ai-brand]').attributes('data-ai-brand')).toBe('claude');
    expect(row.get('[data-final-attempt]').text()).toBe('final attempt 2 of 2');
    expect(row.text()).toContain('Duration2.4s');
    expect(row.text()).toContain('Cost$0.0011');
    expect(row.text()).toContain('Tokens2,380 in · 412 out');
    expect(row.text()).toContain('Promptp9');
    expect(row.text()).toMatch(/Ran.*24 Nov 2026/);
    const others = row.get('details[data-other-attempts]');
    expect(others.get('summary').text()).toBe('Previous attempts · 1 · $0.0004');
    const failed = others.get('li[data-attempt="failed"]');
    expect(failed.text()).toContain('rate limited · too many requests');
    expect(failed.text()).toContain('30.0s · $0.0004');
  });

  it('gives a rule the same row with its glyph, no model figures and no attempts', async () => {
    const wrapper = show([rule]);
    await flushPromises();
    const row = wrapper.get('li[data-pass="post-tags"]');
    expect(row.text()).toContain('Section rule');
    expect(row.find('[data-ai-brand]').exists()).toBe(false);
    expect(row.get('[data-pass-brand] [role="img"]').attributes('aria-label')).toBe('Section rule');
    expect(row.text()).not.toContain('Cost');
    expect(row.text()).toContain('Rulesection-implied@1');
    expect(row.find('details').exists()).toBe(false);
  });

  it('says a pass without an inference row has no logged cost', async () => {
    const wrapper = show([{ ...listing, attempts: [], answer: { ...listing.answer, costMicroUsd: undefined } }]);
    await flushPromises();
    const row = wrapper.get('li[data-pass="extract-listing"]');
    expect(row.text()).toContain('Costnot logged');
    expect(row.find('[data-final-attempt]').exists()).toBe(false);
  });

  it('adds the source’s capture processors in the same shape, their fields and output folded', async () => {
    const wrapper = show([rule], [processor, { ...processor, contentSourceId: 'private-source', processor: 'hidden' }]);
    await flushPromises();
    expect(session.readPostProcessing).toHaveBeenCalledWith('olx', 'post', expect.any(AbortSignal));
    const row = wrapper.get('li[data-processor]');
    expect(wrapper.findAll('li[data-processor]')).toHaveLength(1);
    expect(row.get('[data-ai-brand]').attributes('data-ai-brand')).toBe('claude');
    expect(row.text()).toContain('rental-terms@2');
    expect(row.text()).toContain('older capture');
    expect(row.text()).toContain('Promptp3');
    expect(row.get('[aria-label="Deposit"]').text()).toContain('Explicitly absent');
    expect(row.get('[aria-label="Advance rent"]').text()).toContain('duration · count:3');
    expect(row.get('pre').text()).toContain('"schema": "rental-terms@2"');
  });

  it('says a pass was given up, with its error and the host verb in the tooltip', async () => {
    const wrapper = show([
      rule,
      { ...listing, status: 'failed', errorType: 'badRequest', isParked: true, failureCount: 12 },
    ]);
    await flushPromises();
    expect(wrapper.find('li[data-pass="post-tags"] [data-parked]').exists()).toBe(false);
    const pill = wrapper.get('li[data-pass="extract-listing"] [data-parked="extract-listing"]');
    expect(pill.text()).toBe('Gave up after 12 tries');
    await pill.trigger('focus');
    await vi.waitFor(() => {
      expect(document.body.textContent).toContain('processing rerun --posts post --use-case extract-listing');
    });
    expect(document.body.textContent).toContain('Last error: badRequest');
    expect(document.body.textContent).not.toContain('The answer shown is from an earlier try.');
  });

  it('hides the section when the post has no pass and the host serves no processors', async () => {
    const wrapper = show([]);
    await flushPromises();
    expect(wrapper.find('[aria-label="Processing passes"]').exists()).toBe(false);
  });
});
