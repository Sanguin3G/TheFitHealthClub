// https://nuxt.com/docs/api/configuration/nuxt-config
const siteUrl = process.env.NUXT_PUBLIC_SITE_URL || 'https://thefit.vn'

export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  devtools: { enabled: true },
  devServer: { port: 3100 }, // 3000 is taken by Dockhand

  // Smooth page-to-page transitions (View Transitions API); browsers without it just switch.
  experimental: { viewTransition: true },

  modules: [
    '@nuxtjs/i18n',
    '@nuxtjs/color-mode',
    '@nuxt/image',
    '@nuxt/fonts',
    'nuxt-security',
    '@nuxtjs/sitemap',
    '@nuxtjs/robots',
    'nuxt-schema-org',
    '@nuxt/icon',
    '@vueuse/nuxt',
  ],

  // Phosphor duotone for UI, Simple Icons for brand logos; bundled locally, no icon CDN.
  icon: {
    mode: 'svg',
    serverBundle: { collections: ['ph', 'simple-icons', 'flag'] },
    clientBundle: { scan: true },
  },

  css: ['~/assets/css/main.css', '~/assets/css/menu.css'],

  runtimeConfig: {
    apiBase: 'http://localhost:5080', // NUXT_API_BASE; private network URL in production
    public: { siteUrl },
  },

  site: { url: siteUrl, name: 'The Fit Gym & Pilates' },

  i18n: {
    defaultLocale: 'vi',
    strategy: 'prefix_except_default',
    baseUrl: siteUrl,
    detectBrowserLanguage: false,
    customRoutes: 'meta', // localized paths via definePageMeta({ i18n: { paths } })
    locales: [
      { code: 'vi', language: 'vi-VN', name: 'Tiếng Việt', file: 'vi.json' },
      { code: 'en', language: 'en-US', name: 'English', file: 'en.json' },
      { code: 'zh', language: 'zh-CN', name: '中文', file: 'zh.json' },
    ],
  },

  colorMode: {
    preference: 'system',
    fallback: 'dark',
    classSuffix: '',
    storageKey: 'thefit-color-mode',
  },

  // Self-hosted at build time, so fonts load for visitors who can't reach Google.
  fonts: {
    defaults: { weights: [400, 500, 600], subsets: ['latin', 'latin-ext', 'vietnamese'] },
  },

  security: {
    // Railway's proxy makes every visitor share one IP here; rate limiting lives in the API instead.
    rateLimiter: false,
    headers: {
      contentSecurityPolicy: {
        'img-src': ["'self'", 'data:', 'https:'],
        'frame-src': ["'self'", 'https://maps.google.com', 'https://www.google.com'],
        'upgrade-insecure-requests': process.env.NODE_ENV === 'production',
      },
    },
  },

  robots: { disallow: ['/admin'] },
})
