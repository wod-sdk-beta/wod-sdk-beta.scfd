import { describe, expect, it } from 'vitest';
import type { ContentSourceOverviewModel } from '../src/contracts';
import {
  contentSourceLastCollection,
  contentSourcePauseReason,
  contentSourceRunState,
  contentSourceStateLabel,
  contentSourceUnavailableReason,
} from '../src/admin/scfdConsole/ContentSourcePresentation';

const success = { runId: 'run-1', pipelineId: 'fairs', at: '2026-11-01T10:00:00Z', status: 'completed' as const };
const source = {
  contentSourceId: 'craft-fair',
  isAvailable: false,
  status: 'healthy',
  contentSourceStatus: 'active',
  sections: [{ pipelineId: 'fairs', isPaused: false }],
  lastPostFollowUpCapture: success,
  lastSuccessfulPostFollowUpCapture: success,
} as unknown as ContentSourceOverviewModel;

describe('a source this host has not loaded', () => {
  it('reads "Not available" over every other state it could have', () => {
    const states: Partial<ContentSourceOverviewModel>[] = [
      { status: 'healthy' },
      { status: 'collecting' },
      { status: 'needsAttention' },
      { status: 'idle' },
      { status: 'idle', sections: [] },
      { contentSourceStatus: 'unavailable' },
      { contentSourceStatus: 'retired' },
    ];
    for (const state of states) expect(contentSourceStateLabel({ ...source, ...state })).toBe('Not available');
    expect(contentSourceStateLabel({ ...source, isAvailable: true })).toBe('Idle');
  });

  it('gives the reason only for such a source, and none before the source is read', () => {
    expect(contentSourceUnavailableReason(source)).toBe(
      'This host has not loaded the package that reads this source. Collected posts stay readable.',
    );
    expect(contentSourceUnavailableReason({ isAvailable: true })).toBe('');
    expect(contentSourceUnavailableReason(undefined)).toBe('');
  });

  it('counts under no run state, so no filter or count takes it as running or healthy', () => {
    expect(contentSourceRunState(source)).toBeUndefined();
    expect(contentSourceRunState({ ...source, isAvailable: true })).toBe('healthy');
  });

  it('shows its last success in place of a run left queued or running, and any ended run as it is', () => {
    for (const status of ['queued', 'running'] as const) {
      const unfinished = { ...source, lastPostFollowUpCapture: { ...success, runId: 'run-2', status } };
      const shown = contentSourceLastCollection(unfinished as ContentSourceOverviewModel);
      expect(shown?.runId).toBe('run-1');
      const loaded = { ...unfinished, isAvailable: true } as ContentSourceOverviewModel;
      expect(contentSourceLastCollection(loaded)?.runId).toBe('run-2');
    }
    const failed = { ...source, lastPostFollowUpCapture: { ...success, runId: 'run-3', status: 'failed' as const } };
    expect(contentSourceLastCollection(failed as ContentSourceOverviewModel)?.runId).toBe('run-3');
  });
});

describe('a source in a state of a newer server', () => {
  it('names the state by its code', () => {
    const state = 'loginRequired' as ContentSourceOverviewModel['contentSourceStatus'];
    expect(contentSourcePauseReason(state)).toBe(
      'This source is login required. Its reading state cannot be changed here.',
    );
  });
});
