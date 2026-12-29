<script setup lang="ts" generic="Value extends string">
import { computed } from 'vue';
import {
  SelectPicker,
  SelectPickerContent,
  SelectPickerItem,
  SelectPickerTrigger,
  SelectPickerValue,
} from '@wod-sdk-beta/fe/presentation/forms';

/** A named choice control that emits the selected value. */
defineOptions({ name: 'ChoicePicker' });
const props = withDefaults(
  defineProps<{
    modelValue: Value;
    choices: readonly { readonly value: Value; readonly label: string; readonly text?: string }[];
    /** The control's accessible name. */
    label: string;
    isDisabled?: boolean;
    isSearchable?: boolean;
    hasTriggerWidth?: boolean;
    /** Shown while the value matches no choice. */
    placeholder?: string;
  }>(),
  { isDisabled: false, isSearchable: false, hasTriggerWidth: false, placeholder: undefined },
);
const emit = defineEmits<{ 'update:modelValue': [value: Value] }>();
const options = computed(() => props.choices.map((item) => ({ itemKey: item.value, ...item })));
/** The value the field shows; none, so the placeholder shows, when a field that has one holds no choice's value. */
const shown = computed(() =>
  props.placeholder !== undefined && !props.choices.some(({ value }) => value === props.modelValue)
    ? null
    : props.modelValue,
);

function pick(value: Value | null) {
  if (value !== null && value !== props.modelValue) emit('update:modelValue', value);
}
</script>

<template>
  <SelectPicker :model-value="shown" :options="options" :is-disabled="props.isDisabled" @update:model-value="pick">
    <SelectPickerTrigger v-bind="{ 'aria-label': props.label }" class="min-w-0">
      <SelectPickerValue :placeholder="props.placeholder" />
    </SelectPickerTrigger>
    <!-- A window as low as a phone on its side has no room for the list's own height. -->
    <SelectPickerContent
      :is-searchable="props.isSearchable"
      :has-trigger-width="props.hasTriggerWidth"
      class="[@media(max-height:499px)]:[&_[role=listbox]]:max-h-40"
    >
      <SelectPickerItem v-for="option in options" :key="option.itemKey" v-bind="option" />
    </SelectPickerContent>
  </SelectPicker>
</template>
