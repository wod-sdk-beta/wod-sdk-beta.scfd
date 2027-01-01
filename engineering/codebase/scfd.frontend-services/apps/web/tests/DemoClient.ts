import { DemoAnswerTexts } from '../src/application/texts/DemoAnswerTexts';
import { createDemoScfdClient } from '../src/integration/demo/CreateDemoScfdClient';
import { createDemoSay } from '../src/integration/demo/DemoTexts';

/** The demo's client over its own words. */
export const demoClient = (failingReads?: readonly string[]) => createDemoScfdClient(DemoAnswerTexts, failingReads);

/** Says the demo's texts. */
export const sayDemoText = createDemoSay(DemoAnswerTexts);
