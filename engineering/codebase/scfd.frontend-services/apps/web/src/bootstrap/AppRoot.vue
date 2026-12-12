<script setup lang="ts">
import { AuthProvider } from '@wod-sdk-beta/fe/auth';
import { DeviceClass, provideDeviceTargets, TailwindBreakpoints } from '@wod-sdk-beta/fe/foundation/device';
import { ColorModeProvider } from '@wod-sdk-beta/fe/foundation/primitives';
import { RouteAnnouncer } from '@wod-sdk-beta/fe/router';
import { provide } from 'vue';
import { RouterView } from 'vue-router';
import { createScfdIdentity, ScfdIdentityKey } from '../application/identity/UseScfdIdentity';
import { ThemeStorageKey } from './theme';

defineOptions({ name: 'AppRoot' });
/** The classes the console serves; `AppFrame` follows the one provided here. */
provideDeviceTargets([DeviceClass.Phone, DeviceClass.Tablet, DeviceClass.Desktop], TailwindBreakpoints);
const demo = import.meta.env.MODE === 'demo';
const identity = createScfdIdentity(!demo);
provide(ScfdIdentityKey, identity);
</script>

<template>
  <ColorModeProvider :storage-key="ThemeStorageKey">
    <AuthProvider
      :strategy="identity.strategy"
      :bridge="identity.bridge"
      :resolve-on-mount="!demo"
      :on-resolve-error="identity.resolveError"
    >
      <RouteAnnouncer />
      <RouterView />
    </AuthProvider>
  </ColorModeProvider>
</template>
