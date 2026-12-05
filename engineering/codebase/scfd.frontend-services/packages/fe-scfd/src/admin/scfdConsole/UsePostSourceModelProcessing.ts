import { computed, toValue, type MaybeRefOrGetter } from 'vue';
import { ModelProcessingMode } from '../../contracts';
import { useScfdConsole } from './ScfdConsole';

export const ModelProcessingChoices: readonly { readonly value: ModelProcessingMode; readonly label: string }[] = [
  { value: ModelProcessingMode.Off, label: 'Off' },
  { value: ModelProcessingMode.Manual, label: 'Manual' },
  { value: ModelProcessingMode.Auto, label: 'Automatic' },
];

/** Reads and updates the source policy shared by Settings and the Instagram Post Content Processing card. */
export function usePostSourceModelProcessing(postSourceId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  const mode = computed<ModelProcessingMode | undefined>(() => {
    const source = session.postSourceOf(toValue(postSourceId));
    if (source?.modelProcessing) return source.modelProcessing;
    return source?.isAiAllowed === true ? 'auto' : source?.isAiAllowed === false ? 'off' : undefined;
  });
  const canManage = computed(() => session.canOperate.value && session.can('sources:manage'));
  const canChange = computed(() => canManage.value && !session.pending.value && mode.value !== undefined);

  function setMode(value: ModelProcessingMode) {
    if (canChange.value && mode.value !== value)
      void session.updatePostSource(toValue(postSourceId), { modelProcessing: value });
  }

  return { mode, canManage, canChange, setMode };
}
