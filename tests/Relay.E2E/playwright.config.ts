import { defineConfig, devices } from '@playwright/test';
import { WEB, storageStatePath } from './lib/env';

// The API helpers call https://localhost:7203 directly, which serves the ASP.NET Core dev
// certificate. Node does not read the OS trust store, so accept it here; the suite only ever
// talks to the local stack.
process.env.NODE_TLS_REJECT_UNAUTHORIZED ??= '0';

/**
 * Runs against the Aspire stack (dotnet run --project src/Relay.AppHost); it is not started here.
 * Browsers: Chromium (the real Edge channel too when E2E_EDGE=1 and Edge is installed), and Safari
 * on iPhone and iPad (WebKit with device emulation). Specs run as the regular user unless they pick
 * a role with `test.use({ storageState })`.
 */
const common = {
  baseURL: WEB,
  ignoreHTTPSErrors: true,
  locale: 'en-GB',
  timezoneId: 'UTC',
  storageState: storageStatePath('user'),
  trace: 'retain-on-failure' as const,
  screenshot: 'only-on-failure' as const,
};

const desktopOnly = /\.desktop\.spec\.ts$/;
const perDevice = ['setup', 'api', 'chromium', 'iphone', 'ipad', ...(process.env.E2E_EDGE ? ['edge'] : [])];
const bulk = [['chromium', 'Desktop Chrome'], ['iphone', 'iPhone 15'], ['ipad', 'iPad Pro 11']] as const;

export default defineConfig({
  testDir: './tests',
  globalSetup: './global-setup.ts',
  timeout: 90_000,
  expect: { timeout: 15_000 },
  fullyParallel: false,
  workers: 2,
  retries: 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: common,
  projects: [
    { name: 'setup', testMatch: /auth\.setup\.ts/, use: { ...devices['Desktop Chrome'], storageState: { cookies: [], origins: [] } } },
    // API-level checks (validation, mail content) run once, not per browser.
    { name: 'api', testMatch: /\.api\.spec\.ts$/, dependencies: ['setup'] },
    {
      name: 'chromium',
      testMatch: /\.(ui|desktop)\.spec\.ts$/,
      use: { ...devices['Desktop Chrome'], ...common },
      dependencies: ['setup'],
    },
    ...(process.env.E2E_EDGE
      ? [{
          name: 'edge',
          testMatch: /\.(ui|desktop)\.spec\.ts$/,
          use: { ...devices['Desktop Edge'], channel: 'msedge', ...common },
          dependencies: ['setup'],
        }]
      : []),
    {
      name: 'iphone',
      testMatch: /\.ui\.spec\.ts$/,
      testIgnore: desktopOnly,
      use: { ...devices['iPhone 15'], ...common },
      dependencies: ['setup'],
    },
    {
      name: 'ipad',
      testMatch: /\.ui\.spec\.ts$/,
      testIgnore: desktopOnly,
      use: { ...devices['iPad Pro 11'], ...common },
      dependencies: ['setup'],
    },
    // App-wide mail settings: after everything that waits for mail.
    {
      name: 'global',
      testMatch: /\.global\.spec\.ts$/,
      use: { ...devices['Desktop Chrome'], ...common },
      dependencies: perDevice,
    },
    // Hundreds of creates each, every one notifying and mailing the department: last, so no spec waiting for
    // a particular notice or mail sits behind them in the outbox.
    ...bulk.map(([name, device]) => ({
      name: `bulk-${name}`,
      testMatch: /\.bulk\.spec\.ts$/,
      use: { ...devices[device], ...common },
      dependencies: [...perDevice, 'global'],
    })),
  ],
});
