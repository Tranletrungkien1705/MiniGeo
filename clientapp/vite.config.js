import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// SPA build ra thẳng ../wwwroot để ASP.NET serve tĩnh. emptyOutDir=false để giữ file khác trong wwwroot.
export default defineConfig({
  plugins: [react()],
  base: '/',
  build: {
    sourcemap: false,
    outDir: '../wwwroot',
    emptyOutDir: false,
    assetsDir: 'assets',
    rollupOptions: {
      output: {
        manualChunks(id) {
          if (id.includes('node_modules/leaflet')) return 'vendor-leaflet'
          if (
            id.includes('node_modules/react') ||
            id.includes('node_modules/scheduler') ||
            id.includes('node_modules/@remix-run')
          ) {
            return 'vendor-react'
          }
          if (id.includes('/src/vinacore-ui/')) return 'vinacore-ui'
          if (id.includes('/src/pages/Vn34ProvinceStudioPage')) return 'vn34-studio'
        }
      }
    }
  },
  server: {
    proxy: { '/api': 'http://localhost:5080' }
  }
})
