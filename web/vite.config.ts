import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Em desenvolvimento, o Vite repassa /api para a API .NET (sem precisar de CORS).
export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api': {
        target: process.env.API_URL ?? 'http://localhost:5080',
        timeout: 300_000,
        proxyTimeout: 300_000,
      },
    },
  },
})
