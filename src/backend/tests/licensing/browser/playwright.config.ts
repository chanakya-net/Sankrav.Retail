import { defineConfig } from '@playwright/test';

/**
 * Chromium against the real images of an isolated full Compose stack, started by
 * scripts/dev/test-licensing-stack.sh --case browser. Nothing is mocked or intercepted:
 * the merchant web proxies to the merchant API and PostgreSQL, and the admin web is served by its shipping runtime server.
 */
const artifacts = process.env['LICENSING_STACK_ARTIFACTS'] ?? '/tmp/sankrav-retail-licensing-stack-browser';

export default defineConfig({
  testDir: '.',
  testMatch: ['licensing-stack.spec.ts'],
  outputDir: `${artifacts}/playwright`,
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 120_000,
  reporter: [['list']],
  use: {
    browserName: 'chromium',
    locale: 'en-IN',
    timezoneId: 'Asia/Kolkata',
    serviceWorkers: 'allow',
    trace: 'off',
    screenshot: 'off',
    video: 'off',
  },
});
