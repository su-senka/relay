
import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';




const bffTarget = process.env.BFF_URL ?? 'https://localhost:7203';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/bff': { target: bffTarget, secure: false },
      '/api': { target: bffTarget, secure: false },
      '/signin-oidc': { target: bffTarget, secure: false },
      '/signout-callback-oidc': { target: bffTarget, secure: false },
    },
  },
  build: {
    outDir: 'dist',
    // 'hidden': the .map files are written for local debugging but the bundle carries no sourceMappingURL
    // comment; the Docker image deletes them (they were served before sign-in).
    sourcemap: 'hidden',
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: './src/test/setup.ts',
  },
});
