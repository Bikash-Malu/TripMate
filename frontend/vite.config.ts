/// <reference types="vitest/config" />
import path from 'node:path'
import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': path.resolve(import.meta.dirname, 'src') } },
  server: { port: 5173 },
  // The PDF library is only imported when a button is clicked; pre-bundling it keeps the dev server from re-optimising mid-session.
  optimizeDeps: { include: ['jspdf'] },
  test: {
    environment: 'jsdom',
    // Same origin as the mocked API so jsdom does not enforce CORS on MSW responses.
    environmentOptions: { jsdom: { url: 'http://localhost:5087' } },
    globals: true,
    setupFiles: ['./src/tests/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
  },
})

