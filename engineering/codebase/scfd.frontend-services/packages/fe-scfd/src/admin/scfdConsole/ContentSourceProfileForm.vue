<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { TextInput } from '@wod-sdk-beta/fe/presentation/forms';
import { type PipelineModel, type PipelineUpdate, ScfdScopeConstants } from '../../contracts';
import { consoleTexts } from './ConsoleLanguage';
import { useScfdConsole } from './ScfdConsole';
import { profileLimitValue, type ContentSourceProfileSchema } from './ContentSourceProfileSchema';
import { ButtonType } from '@wod-sdk-beta/fe/foundation/dom';

/** Saves a profile and its run bounds; creating a profile never enables a schedule. */
defineOptions({ name: 'ContentSourceProfileForm' });
const props = defineProps<{ contentSourceId: string; schema: ContentSourceProfileSchema; pipeline?: PipelineModel }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().settings.profile);
const formId = useId();
const url = ref('');
/** Each bound as the text its input holds; `Number` reads it back. */
const values = ref<Record<string, string>>({});
const profileUrl = computed(() => props.schema.fixedUrl ?? url.value.trim());
const createLabel = computed(() => (props.schema.fixedUrl ? texts.value.create : texts.value.add));
const disabled = computed(
  () => session.pending.value || !session.canOperate.value || !session.can(ScfdScopeConstants.pipelinesManage),
);
const valid = computed(() => {
  if (!props.pipeline) {
    try {
      const target = new URL(profileUrl.value);
      if (!['https:', 'http:'].includes(target.protocol) || target.username || target.password) return false;
    } catch {
      return false;
    }
  }
  return props.schema.limits.every((bound) => {
    const value = Number(values.value[bound.key]);
    return Number.isSafeInteger(value) && value >= bound.minimum && value <= bound.maximum;
  });
});
watch(
  () =>
    JSON.stringify([
      props.contentSourceId,
      props.schema.fixedUrl,
      props.pipeline?.id,
      props.pipeline?.limits,
      props.schema.limits,
    ]),
  () => {
    values.value = Object.fromEntries(
      props.schema.limits.map((bound) => [bound.key, String(profileLimitValue(bound, props.pipeline?.limits))]),
    );
  },
  { immediate: true },
);
watch([() => props.contentSourceId, () => props.schema.fixedUrl], () => {
  url.value = '';
});
async function save() {
  if (disabled.value || !valid.value) return;
  const limits: NonNullable<PipelineUpdate['limits']> = Object.fromEntries(
    props.schema.limits.map((bound) => [bound.key, Number(values.value[bound.key])]),
  );
  if (props.pipeline) await session.savePipelineLimits(props.pipeline.id, limits);
  else if (await session.declareCustomPipeline(props.contentSourceId, profileUrl.value, limits)) url.value = '';
}
</script>

<template>
  <form class="grid min-w-0 gap-3" :aria-label="pipeline ? texts.limits : createLabel" @submit.prevent="save">
    <div v-if="!pipeline" class="grid gap-1.5">
      <p v-if="schema.fixedUrl" class="text-sm wrap-anywhere">{{ schema.fixedUrl }}</p>
      <label v-else :for="`${formId}-url`" class="text-sm font-medium">{{ schema.title }}</label>
      <TextInput
        v-if="!schema.fixedUrl"
        :id="`${formId}-url`"
        v-model="url"
        :is-required="true"
        :is-disabled="disabled"
        class="min-w-0"
        v-bind="{ type: 'url', 'aria-describedby': `${formId}-description` }"
      />
      <p :id="`${formId}-description`" class="text-xs text-muted-foreground">{{ schema.description }}</p>
    </div>
    <div class="flex flex-wrap items-end gap-3">
      <div v-for="bound in schema.limits" :key="bound.key" class="grid min-w-28 flex-1 gap-1.5">
        <label :for="`${formId}-${bound.key}`" class="text-sm font-medium">{{ bound.title }}</label>
        <TextInput
          :id="`${formId}-${bound.key}`"
          v-model="values[bound.key]"
          :is-required="true"
          :is-disabled="disabled"
          step="1"
          :min="bound.minimum"
          :max="bound.maximum"
          class="min-w-0"
          v-bind="{ type: 'number', 'aria-describedby': `${formId}-${bound.key}-range` }"
        />
        <p :id="`${formId}-${bound.key}-range`" class="text-xs text-muted-foreground">
          {{ bound.minimum }}–{{ bound.maximum }}
          <span v-if="bound.description">· {{ bound.description }}</span>
        </p>
      </div>
      <Button :type="ButtonType.Submit" :variant="ButtonVariant.Outline" :is-disabled="disabled || !valid">
        {{ pipeline ? texts.save : createLabel }}
      </Button>
    </div>
    <p v-if="!pipeline" class="text-xs text-muted-foreground">{{ texts.manualOnly }}</p>
  </form>
</template>
