import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';

const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const choices = [
  { value: 'day', label: 'Every day' },
  { value: 'week', label: 'Every week' },
];

function mountPicker(props: { modelValue: string; isDisabled?: boolean; placeholder?: string }) {
  const wrapper = mount(ChoicePicker, { props: { choices, label: 'Repeat', ...props }, attachTo: document.body });
  wrappers.push(wrapper);
  return wrapper;
}
const field = (wrapper: VueWrapper) => wrapper.get('[role="combobox"]');
async function optionsOf(wrapper: VueWrapper) {
  await field(wrapper).trigger('click');
  await flushPromises();
  return [...document.querySelectorAll<HTMLElement>('[role="option"]')];
}

describe('choice picker', () => {
  it('names its field and shows the chosen label, or the placeholder while nothing matches', () => {
    const chosen = field(mountPicker({ modelValue: 'week' }));
    expect(chosen.attributes('aria-label')).toBe('Repeat');
    expect(chosen.text()).toBe('Every week');
    expect(field(mountPicker({ modelValue: '', placeholder: 'Choose' })).text()).toBe('Choose');
  });

  it('lists the choices in order and emits the picked value, but not the one already chosen', async () => {
    const wrapper = mountPicker({ modelValue: 'week' });
    const options = await optionsOf(wrapper);
    expect(options.map((option) => option.textContent?.trim())).toEqual(['Every day', 'Every week']);
    options[1]!.click();
    await flushPromises();
    expect(wrapper.emitted('update:modelValue')).toBeUndefined();
    (await optionsOf(wrapper))[0]!.click();
    await flushPromises();
    expect(wrapper.emitted('update:modelValue')).toEqual([['day']]);
  });

  it('opens nothing while disabled', async () => {
    expect(await optionsOf(mountPicker({ modelValue: 'day', isDisabled: true }))).toEqual([]);
  });
});
