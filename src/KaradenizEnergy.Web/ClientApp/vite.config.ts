import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// Geliştirme: Vite (5173) /api isteklerini ASP.NET Core'a (5018) yönlendirir.
// Derleme: çıktı doğrudan backend'in wwwroot klasörüne yazılır; tek süreç hem API hem arayüzü sunar.
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: { '/api': 'http://localhost:5018' },
  },
  build: {
    outDir: '../wwwroot',
    emptyOutDir: true,
  },
})
