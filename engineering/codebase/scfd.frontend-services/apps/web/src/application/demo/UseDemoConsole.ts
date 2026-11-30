import { ref, shallowRef } from 'vue';
import { createDemoScfdClient } from '../../integration/demo/CreateDemoScfdClient';

/**
 * Owns the optional synthetic client independently of the shared presentation package. Both uses check the build mode
 * literally, so a production build folds them away and drops the demo client and its data.
 */
export function useDemoConsole() {
  const demo = import.meta.env.MODE === 'demo';
  const session = ref(0);
  const client = shallowRef(import.meta.env.MODE === 'demo' ? createDemoScfdClient() : undefined);
  function reset() {
    if (import.meta.env.MODE !== 'demo') return;
    client.value = createDemoScfdClient();
    session.value++;
  }
  return { demo, session, client, reset };
}
