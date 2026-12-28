import type { VueWrapper } from '@vue/test-utils';
import type { LucideIcon } from 'lucide-vue-next';

/** Whether `element` draws the icon, matched as a component, so a test never reads the classes the icon set writes. */
export function hasIcon(wrapper: VueWrapper, element: Element, icon: LucideIcon) {
  return wrapper.findAllComponents(icon).some((found) => element.contains(found.element));
}
