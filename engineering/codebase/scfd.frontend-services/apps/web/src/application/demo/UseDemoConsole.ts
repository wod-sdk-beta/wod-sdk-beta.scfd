import { ref, shallowRef } from 'vue';
import { createDemoScfdClient } from '../../integration/demo/CreateDemoScfdClient';
import { shellTexts } from '../language/ShellLanguage';

/** Owns the optional synthetic client independently of the shared presentation package; a production build drops it. */
export function useDemoConsole() {
  const demo = import.meta.env.MODE === 'demo';
  const session = ref(0);
  /** `?fail=pipelines,runs` opens the demo with those reads failing; Reset demo ends it. */
  const failing = new URLSearchParams(window.location.search).get('fail')?.split(',') ?? [];
  const demoTexts = () => shellTexts().demoServer;
  const client = shallowRef(import.meta.env.MODE === 'demo' ? createDemoScfdClient(demoTexts, failing) : undefined);
  function reset() {
    if (import.meta.env.MODE !== 'demo') return;
    client.value = createDemoScfdClient(demoTexts);
    session.value++;
  }
  return { demo, session, client, reset };
}
