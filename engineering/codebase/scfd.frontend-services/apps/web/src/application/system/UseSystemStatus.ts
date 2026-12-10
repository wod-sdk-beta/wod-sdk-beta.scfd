import { onScopeDispose, shallowRef } from 'vue';
import { useRunningVersion } from '@wow-two-beta/fe/foundation/net';
import type { SystemStatus } from '../../domain/system/SystemStatus';
import { systemApi } from '../../integration/system';

/** Follows the backend's status, and the release the host serves, for this component's lifetime. */
export function useSystemStatus(enabled = true) {
  const controller = new AbortController();
  const status = shallowRef<SystemStatus | null>(null);
  const { version } = useRunningVersion(async () => {
    if (!enabled) return null;
    const result = await systemApi.getStatus(controller.signal);
    if (controller.signal.aborted || !result.ok) return null;
    status.value = result.value;
    return result.value.version;
  });
  onScopeDispose(() => controller.abort());

  return { status, runningVersion: version };
}
