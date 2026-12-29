import vue from '@vitejs/plugin-vue';
import { defineConfig } from 'vitest/config';

export default defineConfig({
  plugins: [vue()],
  test: {
    environment: 'happy-dom',
    include: ['tests/**/*.test.ts'],
    setupFiles: ['tests/Setup.ts'],
    restoreMocks: true,
    // The load-more tests redraw dozens of rows, 2 s alone, so a loaded machine reaches the 5 s default.
    testTimeout: 15_000,
  },
});
