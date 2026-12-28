import { computed, ref } from 'vue';
import { ScfdScopeConstants, type ScfdScope } from '../../contracts';
import type { ScfdConsoleOptions } from './ScfdConsole';

/** The scopes that change sources and run or change pipelines, which the server allows an operator alone. @internal */
const OperatorScopes: readonly ScfdScope[] = [
  ScfdScopeConstants.contentSourcesManage,
  ScfdScopeConstants.pipelinesRun,
  ScfdScopeConstants.pipelinesManage,
];

/** Every scope, which an operator's key holds. @internal */
const EveryScope: readonly string[] = Object.values(ScfdScopeConstants);

/** What the session may do: whether it operates SCFD, and the scopes it holds. */
export function createAccessStore(options: ScfdConsoleOptions) {
  /** Whether the server answered that the console's own key operates SCFD. */
  const isOperatorKey = ref(false);
  /** Whether the session operates SCFD: as the host says, else as the server answered for the console's own key. */
  const canOperate = computed(() => options.isOperator ?? isOperatorKey.value);
  /** The scopes the session holds: as the host says, or every one for an operator's key; else nobody told. */
  const permissions = computed(() => options.permissions ?? (isOperatorKey.value ? EveryScope : undefined));
  /** Whether the session's scopes are known; until they are, the server alone decides. */
  const arePermissionsKnown = computed(() => permissions.value !== undefined);

  /** Whether the session may act under a scope; without a permission list the server decides. */
  function can(scope: ScfdScope) {
    if (!canOperate.value && OperatorScopes.includes(scope)) return false;
    return permissions.value === undefined || permissions.value.includes(scope);
  }

  return {
    isOperatorKey,
    canOperate,
    arePermissionsKnown,
    can,
    reset() {
      isOperatorKey.value = false;
    },
  };
}

export type AccessStore = ReturnType<typeof createAccessStore>;
