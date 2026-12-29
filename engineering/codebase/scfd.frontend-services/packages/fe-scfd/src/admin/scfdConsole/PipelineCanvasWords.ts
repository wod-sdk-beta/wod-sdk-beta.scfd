import { consoleTexts } from './ConsoleLanguage';
import type { OperationState } from './OperationState';

// The words of a step, for the canvas and a run's log; read when shown, so a language can change under them.

/** The dashes and underscores a step key joins words with. @internal */
const KeySeparators = /[-_]/g;

/** A step's name; a step this console does not know goes by its key. */
export function stepName(key: string): string {
  const names: Readonly<Partial<Record<string, string>>> = consoleTexts().pipelines.canvas.steps;
  const words = key.replace(KeySeparators, ' ');
  return names[key] ?? words.charAt(0).toUpperCase() + words.slice(1);
}

/** A step's state as its pill and a screen reader say it. */
export function stepStateWords(state: OperationState): string {
  return consoleTexts().pipelines.canvas.states[state];
}
