import {
  ApiFailureFactory,
  createApiClient,
  type ApiFailure,
  type ApiClientOptions,
} from '@wow-two-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wow-two-beta/fe/foundation/results';
import {
  ApiKeyConstants,
  RegistrationRouteConstants,
  type ContainerModel,
  type PipelineModel,
  type SourceModel,
} from '../contracts';

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/** Configures where the registry is reached and with which key. */
export interface RegistryClientOptions extends Pick<ApiClientOptions, 'scope' | 'onUnauthorized' | 'antiforgery'> {
  /** The origin serving the API: empty for the consumer's own backend (Form 1), the service's URL otherwise. */
  readonly baseUrl?: string;
  /** The SCFD API key (`hv_…`) sent in `X-Api-Key`; its scopes decide what the service answers. */
  readonly apiKey?: string;
  /** Whether the browser sends cookies cross-origin; the service's CORS policy must allow it. */
  readonly credentials?: RequestCredentials;
  /** Replaces the global fetch, for tests. */
  readonly fetch?: typeof globalThis.fetch;
}

/** Reads SCFD's registry over HTTP. */
export interface RegistryClient {
  /** Lists the containers the key may see: every one for the operator, the pool and its own for a tenant. */
  listContainers(signal?: AbortSignal): Promise<Result<readonly ContainerModel[], ApiFailure>>;
  /** Lists a container's sources. */
  listSources(containerId: string, signal?: AbortSignal): Promise<Result<readonly SourceModel[], ApiFailure>>;
  /** Lists a container's pipelines. */
  listPipelines(containerId: string, signal?: AbortSignal): Promise<Result<readonly PipelineModel[], ApiFailure>>;
}

/** Accepts an array whose items carry a string `id` and pass `isItem`; the shapes behind it are the be contract's. */
function decodeList<T>(isItem: (item: Record<string, unknown>) => boolean = () => true) {
  return (value: unknown) =>
    Array.isArray(value) &&
    value.every(
      (item) =>
        item !== null &&
        typeof item === 'object' &&
        'id' in item &&
        typeof item.id === 'string' &&
        isItem(item as Record<string, unknown>),
    )
      ? ResultExtensions.ok<readonly T[]>(value as readonly T[])
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Whether a pipeline carries the `scope` object and `schedules` list the console reads on every page. */
export function hasPipelineShape(item: Record<string, unknown>): boolean {
  return (
    item['scope'] !== null &&
    typeof item['scope'] === 'object' &&
    !Array.isArray(item['scope']) &&
    Array.isArray(item['schedules'])
  );
}

/** Creates a client for the registry at `baseUrl` (same origin by default). */
export function createRegistryClient(options: RegistryClientOptions = {}): RegistryClient {
  const client = createApiClient({
    baseUrl: options.baseUrl?.replace(TrailingSlashes, '') ?? '',
    ...(options.apiKey !== undefined ? { defaultHeaders: { [ApiKeyConstants.headerName]: options.apiKey } } : {}),
    ...(options.credentials !== undefined ? { credentials: options.credentials } : {}),
    ...(options.fetch !== undefined ? { fetch: options.fetch } : {}),
    ...(options.scope !== undefined ? { scope: options.scope } : {}),
    ...(options.onUnauthorized !== undefined ? { onUnauthorized: options.onUnauthorized } : {}),
    ...(options.antiforgery !== undefined ? { antiforgery: options.antiforgery } : {}),
  });
  const byContainer = (containerId: string) => ({ [RegistrationRouteConstants.containerIdParameter]: containerId });

  return {
    listContainers(signal) {
      return client.get(RegistrationRouteConstants.containers, {
        ...(signal !== undefined ? { signal } : {}),
        decode: decodeList<ContainerModel>(),
      });
    },
    listSources(containerId, signal) {
      return client.get(RegistrationRouteConstants.sources, {
        query: byContainer(containerId),
        ...(signal !== undefined ? { signal } : {}),
        decode: decodeList<SourceModel>(),
      });
    },
    listPipelines(containerId, signal) {
      return client.get(RegistrationRouteConstants.pipelines, {
        query: byContainer(containerId),
        ...(signal !== undefined ? { signal } : {}),
        decode: decodeList<PipelineModel>(hasPipelineShape),
      });
    },
  };
}
