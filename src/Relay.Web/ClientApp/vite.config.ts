
import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';


// Under Aspire the BFF proxies page requests here, so the browser stays on the BFF origin.
// Run standalone (npm run dev) the proxy below sends API and auth calls to the BFF instead.
const bffTarget = process.env.BFF_URL ?? 'https://localhost:7203';

export default defineConfig({
  plugins: [react()],
  server: {
    // IPv4 on purpose: Node binds "localhost" to ::1 only on Linux, and Aspire checks the client
    // over 127.0.0.1, so the BFF waited for it forever.
    host: '127.0.0.1',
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
    // 'hidden': .map files for local debugging, but no sourceMappingURL in the bundle, so a browser
    // never asks for them.
    sourcemap: 'hidden',
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: './src/test/setup.ts',
  },
});
