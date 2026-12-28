import { mount } from '@vue/test-utils';
import {
  Carousel,
  CarouselNavVariant,
  CarouselNext,
  CarouselPrev,
  CarouselSlide,
  CarouselSlides,
  CarouselViewport,
} from '@wod-sdk-beta/fe/presentation/display';
import { describe, expect, it } from 'vitest';
import { defineComponent, h, nextTick } from 'vue';
import { MediaCardCarouselControls } from '../src/to-extract/presentation/display/overMedia';

const Host = defineComponent(
  () => () =>
    h(Carousel, { canLoop: true }, () => [
      h(CarouselViewport, null, () =>
        h(CarouselSlides, null, () => ['a', 'b'].map((name) => h(CarouselSlide, { key: name }, () => name))),
      ),
      h(MediaCardCarouselControls, { 'data-kind': 'photos' }),
    ]),
);

describe('media card carousel controls', () => {
  it('draws both arrows on glass, each named and carrying the caller’s attributes', () => {
    const wrapper = mount(Host);
    for (const arrow of [CarouselPrev, CarouselNext]) {
      const found = wrapper.getComponent(arrow);
      expect(found.props('variant')).toBe(CarouselNavVariant.Glass);
      expect(found.attributes('data-kind')).toBe('photos');
    }
    expect(wrapper.findAll('button').map((arrow) => arrow.attributes('aria-label'))).toEqual([
      'Previous slide',
      'Next slide',
    ]);
  });

  it('turns the carousel it stands in, round its ends', async () => {
    const wrapper = mount(Host);
    // The carousel counts its slides once they are mounted; until then its arrows are disabled.
    await nextTick();
    const carousel = wrapper.getComponent(Carousel);
    await wrapper.get('[aria-label="Next slide"]').trigger('click');
    await wrapper.get('[aria-label="Next slide"]').trigger('click');
    await wrapper.get('[aria-label="Previous slide"]').trigger('click');
    expect(carousel.emitted('update:index')).toEqual([[1], [0], [1]]);
  });
});
