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
  it('slides the knob to the start or the end and puts the words on the other side', () => {
    const start = mountKnob({ knobSide: 'start' });
    expect(start.attributes('data-knob-side')).toBe('start');
    expect((start.get('[data-knob]').element as HTMLElement).style.insetInlineStart).toBe('3px');
    expect(start.get('[data-knob-words]').classes()).toEqual(expect.arrayContaining(['ps-[46px]', 'pe-3.5']));

    const end = mountKnob({ knobSide: 'end' });
    expect(end.attributes('data-knob-side')).toBe('end');
    expect((end.get('[data-knob]').element as HTMLElement).style.insetInlineStart).toBe('calc(100% - 37px)');
    expect(end.get('[data-knob-words]').classes()).toEqual(expect.arrayContaining(['ps-3.5', 'pe-[46px]']));
  });

  it('emits a click when it acts', async () => {
    const wrapper = mountKnob();
    expect(wrapper.element.tagName).toBe('BUTTON');
    expect(wrapper.attributes('type')).toBe('button');
    await wrapper.trigger('click');
    expect(wrapper.emitted('click')).toHaveLength(1);
  });

  it('blocks the click while disabled and dims and greys the control', async () => {
    const wrapper = mountKnob({ isDisabled: true });
    expect(wrapper.attributes('disabled')).toBeDefined();
    expect(wrapper.classes()).toEqual(expect.arrayContaining(['opacity-35', 'grayscale']));
    expect(mountKnob().classes()).not.toContain('opacity-35');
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

  it('draws the icon in an off knob too, muted, with no dimming of its own', () => {
    const off = mountKnob({ knobTone: 'off' });
    expect(off.find('[data-knob] [data-icon]').exists()).toBe(true);
    expect(off.get('[data-knob]').classes()).toEqual(
      expect.arrayContaining(['border', 'border-border', 'bg-card', 'text-muted-foreground']),
    );
    expect(
      off
        .get('[data-knob]')
        .classes()
        .some((name) => name.startsWith('opacity-')),
    ).toBe(false);
    expect(mountKnob({ knobTone: 'outline' }).find('[data-knob] [data-icon]').exists()).toBe(true);
  });

  it('lights an on track slightly and a soft knob, and fills a solid knob', () => {
    const on = mountKnob({ tone: 'on', knobTone: 'soft' });
    expect(on.classes()).toEqual(
      expect.arrayContaining([
        'border-primary/45',
        'bg-primary/16',
        'text-primary-soft-foreground',
        'enabled:hover:bg-primary/22',
      ]),
    );
    expect(on.get('[data-knob]').classes()).toEqual(expect.arrayContaining(['bg-primary/30', 'text-primary']));
    expect(mountKnob({ knobTone: 'solid' }).get('[data-knob]').classes()).toEqual(
      expect.arrayContaining(['bg-primary', 'text-primary-foreground']),
    );
  });

  it('describes a labelled control by its words', () => {
    const wrapper = mountKnob({}, { 'aria-label': 'Collect now' });
    expect(wrapper.attributes('aria-describedby')).toBe(wrapper.get('[data-knob-words]').attributes('id'));
    expect(mountKnob().attributes('aria-describedby')).toBeUndefined();
  });
});
