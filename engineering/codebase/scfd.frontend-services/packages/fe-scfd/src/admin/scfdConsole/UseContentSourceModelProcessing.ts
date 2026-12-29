import { computed, toValue, type MaybeRefOrGetter } from 'vue';
import { consoleTexts } from './ConsoleLanguage';
import { useScfdConsole } from './ScfdConsole';

/** Reads a source's model processing mode and its label. */
export function useContentSourceModelProcessing(contentSourceId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  const mode = computed(() => session.contentSourceOf(toValue(contentSourceId))?.modelProcessingModeType);
  const label = computed(() => (mode.value ? consoleTexts().settings.modes[mode.value] : undefined));

  return { mode, label };
}
