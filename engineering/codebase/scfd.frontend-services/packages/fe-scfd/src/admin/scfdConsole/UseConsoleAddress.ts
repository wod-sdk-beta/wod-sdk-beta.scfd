import { inject, type InjectionKey } from 'vue';
import type { AddressRouter, FilterAddressOptions } from '../../to-extract/router/hooks/UseFilterAddress';

/** The part of a host's Vue Router the filters use, so this package depends on no router. */
export type ConsoleRouter = AddressRouter;

/** Carries the host's router from the console session to the panels that keep filters in the address. @internal */
export const ConsoleRouterKey: InjectionKey<ConsoleRouter | undefined> = Symbol('scfd.router');

/** Reads where the console's pages keep their filters: the host's router, or without one the window's address. */
export function useConsoleAddress(): FilterAddressOptions {
  return { router: inject(ConsoleRouterKey, undefined), isClearedOnLeave: true };
}
