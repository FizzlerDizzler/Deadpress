import { defineConfig } from 'vitest/config';

export default defineConfig({
  base: './',
  server: {
    port: 5173,
  },
  build: {
    target: 'es2022',
    sourcemap: true,
  },
  test: {
    environment: 'node',
    passWithNoTests: true,
    include: [
      'tests/**/*.{test,spec}.ts',
      'src/**/*.{test,spec}.ts',
      'sim/**/*.{test,spec}.ts',
    ],
  },
});
