
import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';


// Under Aspire the BFF proxies page requests here, so the browser stays on the BFF origin.
// Run standalone (npm run dev) the proxy below sends API and auth calls to the BFF instead.
const bffTarget = process.env.BFF_URL ?? 'https://localhost:7203';

export default defineConfig({
  plugins: [react()],
  server: {
    port: Number(process.env.PORT ?? 5173),
    strictPort: true,
    proxy: {
      '/bff': { target: bffTarget, secure: false },
      '/api': { target: bffTarget, secure: false },
      '/signin-oidc': { target: bffTarget, secure: false },
      '/signout-callback-oidc': { target: bffTarget, secure: false },
    },
  },
  build: {
    outDir: 'dist',
    sourcemap: true,
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: './src/test/setup.ts',
  },
});
