import { computed, toValue, type MaybeRefOrGetter } from 'vue';
import { ModelProcessingModeType } from '../../contracts';
import { useScfdConsole } from './ScfdConsole';

/** The label each model processing mode reads as. @internal */
const ModelProcessingWords: Readonly<Record<ModelProcessingModeType, string>> = {
  [ModelProcessingModeType.Off]: 'Off',
  [ModelProcessingModeType.Manual]: 'Manual',
  [ModelProcessingModeType.Auto]: 'Automatic',
};

/** Reads a source's model processing mode and its label. */
export function useContentSourceModelProcessing(contentSourceId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  const mode = computed<ModelProcessingModeType | undefined>(() => {
    const source = session.contentSourceOf(toValue(contentSourceId));
    if (source?.modelProcessingModeType) return source.modelProcessingModeType;
    return source?.isAiAllowed === true ? 'auto' : source?.isAiAllowed === false ? 'off' : undefined;
  });
  const label = computed(() => (mode.value ? ModelProcessingWords[mode.value] : undefined));

  return { mode, label };
}
