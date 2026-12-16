import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
  plugins: [react(), tailwindcss()],
  build: {
    rollupOptions: {
      output: {
        manualChunks: {
          'vendor-react': ['react', 'react-dom'],
          'vendor-motion': ['motion'],
          'vendor-signalr': ['@microsoft/signalr'],
          'vendor-icons': ['lucide-react'],
        },
      },
    },
  },
  server: {
    port: 5173,
    proxy: {
      '/api': {
        target: 'http://127.0.0.1:5080',
        changeOrigin: true,
      },
      '/hubs': {
        target: 'http://127.0.0.1:5080',
        ws: true,
        changeOrigin: true,
      },
      '/hangfire': {
        target: 'http://127.0.0.1:5080',
        changeOrigin: true,
      },
    },
  },
});
