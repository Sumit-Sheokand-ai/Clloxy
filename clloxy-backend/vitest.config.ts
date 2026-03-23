import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    globals: true,
    environment: 'node',
    include: ['src/__tests__/**/*.test.ts'],
    exclude: ['src/generated/**'],
    coverage: {
      provider: 'v8',
      reporter: ['text', 'lcov'],
      include: ['src/**/*.ts'],
      exclude: ['src/__tests__/**', 'src/generated/**', 'src/db/migrations/**'],
      thresholds: {
        lines: 50,
        functions: 50,
      },
    },
    // Run tests serially to avoid DB connection pool exhaustion
    pool: 'forks',
    poolOptions: { forks: { singleFork: true } },
  },
});
