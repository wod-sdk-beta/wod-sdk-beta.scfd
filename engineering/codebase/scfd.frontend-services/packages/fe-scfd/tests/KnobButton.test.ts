import { mount } from '@vue/test-utils';
import { afterEach, describe, expect, it } from 'vitest';
import { h } from 'vue';
import KnobButton from '../src/admin/scfdConsole/KnobButton.vue';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

function mountKnob(props: Partial<InstanceType<typeof KnobButton>['$props']> = {}, attrs: Record<string, string> = {}) {
  const wrapper = mount(KnobButton, {
    props: { knobSide: 'start', ...props },
    attrs,
    slots: { default: () => 'Next run 2 h', knob: () => h('svg', { 'data-icon': '' }) },
  });
  wrappers.push(wrapper);
  return wrapper;
}

describe('KnobButton', () => {
  it('slides the knob to the start or the end of its track', () => {
    const start = mountKnob({ knobSide: 'start' });
    expect(start.attributes('data-knob-side')).toBe('start');
    expect((start.get('[data-knob]').element as HTMLElement).style.insetInlineStart).toBe('3px');

    const end = mountKnob({ knobSide: 'end' });
    expect(end.attributes('data-knob-side')).toBe('end');
    expect((end.get('[data-knob]').element as HTMLElement).style.insetInlineStart).toBe('calc(100% - 37px)');
  });

  it('emits a click when it acts', async () => {
    const wrapper = mountKnob();
    expect(wrapper.element.tagName).toBe('BUTTON');
    expect(wrapper.attributes('type')).toBe('button');
    await wrapper.trigger('click');
    expect(wrapper.emitted('click')).toHaveLength(1);
  });

  it('blocks the click while disabled and marks the control so', async () => {
    const wrapper = mountKnob({ isDisabled: true });
    expect(wrapper.attributes('disabled')).toBeDefined();
    expect(wrapper.attributes('data-disabled')).toBe('');
    expect(mountKnob().attributes('data-disabled')).toBeUndefined();
    await wrapper.trigger('click');
    expect(wrapper.emitted('click')).toBeUndefined();
  });

  it('marks itself busy and spins the knob in place of its icon while loading', async () => {
    const wrapper = mountKnob({ isLoading: true });
    expect(wrapper.attributes('aria-busy')).toBe('true');
    expect(wrapper.find('[data-knob-spinner]').exists()).toBe(true);
    expect(wrapper.find('[data-icon]').exists()).toBe(false);
    await wrapper.trigger('click');
    expect(wrapper.emitted('click')).toBeUndefined();
    expect(mountKnob().attributes('aria-busy')).toBeUndefined();
  });

  it('renders no button when readonly, and ignores clicks', async () => {
    const wrapper = mountKnob({ readonly: true });
    expect(wrapper.element.tagName).toBe('DIV');
    expect(wrapper.find('button').exists()).toBe(false);
    expect(wrapper.attributes('type')).toBeUndefined();
    expect(wrapper.attributes('disabled')).toBeUndefined();
    await wrapper.trigger('click');
    expect(wrapper.emitted('click')).toBeUndefined();
  });

  it('draws the icon in every knob, and names the tone of the track and of the knob', () => {
    for (const knobTone of ['off', 'outline', 'soft', 'solid', 'stop', 'danger'] as const) {
      const wrapper = mountKnob({ tone: 'on', knobTone });
      expect(wrapper.attributes('data-track-tone')).toBe('on');
      expect(wrapper.get('[data-knob]').attributes('data-knob-tone')).toBe(knobTone);
      expect(wrapper.find('[data-knob] [data-icon]').exists()).toBe(true);
    }
  });

  it('describes a labelled control by its words', () => {
    const wrapper = mountKnob({}, { 'aria-label': 'Collect now' });
    expect(wrapper.attributes('aria-describedby')).toBe(wrapper.get('[data-knob-words]').attributes('id'));
    expect(mountKnob().attributes('aria-describedby')).toBeUndefined();
  });
});
