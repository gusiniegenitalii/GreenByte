import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import { VitePWA } from 'vite-plugin-pwa';

const TUNNEL_HOSTS = ['.trycloudflare.com', '.ngrok-free.app', '.ngrok.app', '.loca.lt', '.lhr.life'];

export default defineConfig({
  plugins: [
    react(),
    VitePWA({
      // Обновление «по кнопке»: новая версия ставится, когда игрок сам нажмёт «Обновить» (не посреди решения миссии).
      registerType: 'prompt',
      includeAssets: ['favicon.svg', 'icons/apple-touch-icon.png'],
      manifest: {
        name: 'GREENBYTE: Autonomous Farm',
        short_name: 'GREENBYTE',
        description: 'Учись программировать на C#, управляя роботом на автономной ферме.',
        lang: 'ru',
        start_url: '/',
        scope: '/',
        display: 'standalone',
        background_color: '#0b130e',
        theme_color: '#0f1a14',
        categories: ['education', 'games'],
        icons: [
          { src: 'icons/icon-192.png', sizes: '192x192', type: 'image/png' },
          { src: 'icons/icon-512.png', sizes: '512x512', type: 'image/png' },
          { src: 'icons/maskable-512.png', sizes: '512x512', type: 'image/png', purpose: 'maskable' }
        ]
      },
      workbox: {
        // оболочка приложения: JS/CSS/HTML/иконки/воркер редактора — в кэше сразу после установки
        globPatterns: ['**/*.{js,css,html,svg,png,woff2,ttf}'],
        maximumFileSizeToCacheInBytes: 8 * 1024 * 1024,   // бандл Phaser крупный
        navigateFallback: '/index.html',
        navigateFallbackDenylist: [/^\/api\//],
        cleanupOutdatedCaches: true,
        runtimeCaching: [
          {
            // справочники миссий, технологий и достижений меняются редко: показываем из кэша и обновляем в фоне
            urlPattern: ({ url, request }) =>
              request.method === 'GET' && /^\/api\/(levels|technologies|achievements)(\/|$)/.test(url.pathname),
            handler: 'StaleWhileRevalidate',
            options: { cacheName: 'api-catalog', expiration: { maxEntries: 60, maxAgeSeconds: 7 * 24 * 3600 } }
          }
          // Намеренно НЕ кэшируются: /api/run, /api/lsp, /api/me, /api/programs, /api/players —
          // это личные или вычисляемые данные, устаревший ответ был бы ошибкой.
        ]
      },
      devOptions: { enabled: false }
    })
  ],
  // allowedHosts: адреса популярных HTTPS-туннелей, чтобы открыть приложение с телефона (PWA требует HTTPS)
  server: { port: 5173, proxy: { '/api': 'http://localhost:5080' }, allowedHosts: TUNNEL_HOSTS },
  preview: { port: 4173, proxy: { '/api': 'http://localhost:5080' }, allowedHosts: TUNNEL_HOSTS },
  build: { chunkSizeWarningLimit: 6000 },
  test: { environment: 'node', exclude: ['**/node_modules/**', '**/e2e/**'] }
});
