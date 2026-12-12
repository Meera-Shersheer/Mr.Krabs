import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    proxy: {
      '/hubs': {
        target: 'http://localhost:5231',
        ws: true,
	  }, 
      '/api': {
        target: 'http://localhost:5231',
        changeOrigin: true,
      },
    },
  },
})
