import { EnglishDemo } from '../src/application/language/texts/EnglishDemo';
import { createDemoScfdClient } from '../src/integration/demo/CreateDemoScfdClient';
import { createDemoSay } from '../src/integration/demo/DemoTexts';

/** The demo's client for an English reader. */
export const demoClient = (failingReads?: readonly string[]) => createDemoScfdClient(() => EnglishDemo, failingReads);

/** Says the demo's texts in English. */
export const sayInEnglish = createDemoSay(() => EnglishDemo);
