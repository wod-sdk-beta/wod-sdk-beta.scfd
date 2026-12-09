import { computed, toValue, type MaybeRefOrGetter } from 'vue';
import { ModelProcessingModeType } from '../../contracts';
import { useScfdConsole } from './ScfdConsole';

export const ModelProcessingChoices: readonly { readonly value: ModelProcessingModeType; readonly label: string }[] = [
  { value: ModelProcessingModeType.Off, label: 'Off' },
  { value: ModelProcessingModeType.Manual, label: 'Manual' },
  { value: ModelProcessingModeType.Auto, label: 'Automatic' },
];

/** Reads and updates the source policy shared by Settings and the Instagram Post Content Processing card. */
export function usePostSourceModelProcessing(postSourceId: MaybeRefOrGetter<string>) {
  const session = useScfdConsole();
  const mode = computed<ModelProcessingModeType | undefined>(() => {
    const source = session.postSourceOf(toValue(postSourceId));
    if (source?.modelProcessingModeType) return source.modelProcessingModeType;
    return source?.isAiAllowed === true ? 'auto' : source?.isAiAllowed === false ? 'off' : undefined;
  });
  const canManage = computed(() => session.canOperate.value && session.can('sources:manage'));
  const canUpdate = computed(() => canManage.value && !session.pending.value && mode.value !== undefined);

  function setMode(value: ModelProcessingModeType) {
    if (canUpdate.value && mode.value !== value)
      void session.updatePostSource(toValue(postSourceId), { modelProcessingModeType: value });
  }

  return { mode, canManage, canUpdate, setMode };
}
