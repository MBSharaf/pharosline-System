import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { brotliCompressSync, constants, gzipSync } from 'node:zlib';
import { defineConfig, type Plugin } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

const HASHED_DIR = 'static';
const MAX_GZIP_LEVEL = 9;
const COMPRESSIBLE = ['.js', '.css', '.svg'];
const FIRST_SCREEN_FONTS = ['cairo-arabic-wght-normal', 'cairo-latin-wght-normal'];

/** The first screen is Arabic text: ask for its fonts together with the script, not after the CSS is read. */
function preloadFonts(): Plugin {
  return {
    name: 'pharos-preload-fonts',
    transformIndexHtml: {
      order: 'post',
      handler: (_html, { bundle }) =>
        Object.keys(bundle ?? {})
          .filter((file) => FIRST_SCREEN_FONTS.some((font) => file.includes(font)))
          .map((file) => ({
            tag: 'link',
            attrs: { rel: 'preload', as: 'font', type: 'font/woff2', href: `/${file}`, crossorigin: true },
            injectTo: 'head' as const,
          })),
    },
  };
}

/** Best compression once at build time; the server only picks the right copy. */
function precompress(): Plugin {
  let outDir = '';
  return {
    name: 'pharos-precompress',
    apply: 'build',
    configResolved(config) {
      outDir = join(config.root, config.build.outDir, HASHED_DIR);
    },
    closeBundle() {
      for (const name of readdirSync(outDir).filter((file) => COMPRESSIBLE.some((ext) => file.endsWith(ext)))) {
        const path = join(outDir, name);
        const source = readFileSync(path);
        writeFileSync(`${path}.br`, brotliCompressSync(source, { params: { [constants.BROTLI_PARAM_QUALITY]: constants.BROTLI_MAX_QUALITY } }));
        writeFileSync(`${path}.gz`, gzipSync(source, { level: MAX_GZIP_LEVEL }));
      }
    },
  };
}

const VENDOR_CHUNKS = [
  { name: 'vendor-react', packages: ['react', 'react-dom', 'scheduler'] },
  { name: 'vendor-motion', packages: ['motion', 'motion-dom', 'motion-utils', 'framer-motion'] },
  { name: 'vendor-signalr', packages: ['@microsoft/signalr'] },
  { name: 'vendor-icons', packages: ['lucide-react'] },
];

export default defineConfig({
  plugins: [react(), tailwindcss(), preloadFonts(), precompress()],
  build: {
    assetsDir: HASHED_DIR,
    rollupOptions: {
      output: {
        manualChunks: (id) =>
          VENDOR_CHUNKS.find((chunk) => chunk.packages.some((name) => id.includes(`/node_modules/${name}/`)))?.name,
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
