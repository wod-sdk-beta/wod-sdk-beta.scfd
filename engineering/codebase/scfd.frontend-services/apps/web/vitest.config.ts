import vue from '@vitejs/plugin-vue';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [vue()],
  define: { __APP_VERSION__: JSON.stringify('test') },
  test: {
    environment: 'happy-dom',
    include: ['tests/**/*.test.ts'],
    setupFiles: ['tests/Setup.ts'],
    restoreMocks: true,
    // The route tests mount the whole console, seconds each, so a loaded machine reaches the 5 s default.
    testTimeout: 15_000,
  },
});
