import { defineAsyncComponent, h, onScopeDispose, type Component } from 'vue';
import { consoleTexts } from './ConsoleLanguage';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';

/** Loads the code of a view, a chunk of its own. */
export type ViewLoader<TView extends Component = Component> = () => Promise<{ readonly default: TView }>;

/** How long a browser that does not say when it is idle is left alone before the other views load (ms). @internal */
const IdleWaitMs = 2000;

/** Holds a view's place while its code loads, as tall as the screen so the page above it stays where it is. @internal */
const ViewLoading = () =>
  h(
    'p',
    { class: 'min-h-dvh text-sm text-muted-foreground', role: 'status', 'data-view-loading': '' },
    consoleTexts().shared.viewLoading,
  );

/** How long a chunk has to answer before the page reloads without it (ms). @internal */
const RefetchMs = 5000;

/**
 * Reloads the page for a chunk that failed, which a browser keeps until then. Safari keeps it over the reload too, until
 * a plain request brings the file; the bundler's preload links name the files. @internal
 */
async function reload() {
  const links = document.querySelectorAll<HTMLLinkElement>('link[rel="modulepreload"]');
  await Promise.allSettled([...links].map(({ href }) => fetch(href, { signal: AbortSignal.timeout(RefetchMs) })));
  window.location.reload();
}

/** Says that a view's code did not load. @internal */
const ViewNotLoaded = () =>
  h(ReadFailure, { what: consoleTexts().shared.view, state: ReadState.Unavailable, retry: reload });

/** Creates a view whose code loads once it is shown. */
export function lazyView<TView extends Component>(loader: ViewLoader<TView>): TView {
  return defineAsyncComponent({ loader, delay: 0, loadingComponent: ViewLoading, errorComponent: ViewNotLoaded });
}

/** Loads the open view's code beside the page's first reads, and that of every view it offers once the page is idle. */
export function useViewLoaders(open: ViewLoader, offered: () => readonly ViewLoader[]) {
  let stop: (() => void) | undefined;
  let isGone = false;
  // One that fails here says so when it is opened.
  const loadAll = () => void Promise.allSettled(offered().map((load) => load()));
  void Promise.allSettled([open()]).then(() => {
    if (isGone) return;
    if ('requestIdleCallback' in window) {
      const idle = window.requestIdleCallback(loadAll);
      stop = () => window.cancelIdleCallback(idle);
    } else {
      const timer = setTimeout(loadAll, IdleWaitMs);
      stop = () => clearTimeout(timer);
    }
  });
  onScopeDispose(() => {
    isGone = true;
    stop?.();
  });
}
