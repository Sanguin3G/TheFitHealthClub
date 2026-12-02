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
    '@primevue/nuxt-module',
  ],

  // Admin UI components (tables, forms, dialogs), prefixed P*: <PButton>, <PDataTable>…
  // Only admin pages use them, so the public site doesn't load them.
  primevue: {
    importTheme: { from: '~/theme/primevue.ts' },
    components: { prefix: 'P' },
    directives: { include: ['Tooltip'] },
  },

  // The admin runs in the browser only: no SEO needed, and the session cookie never has to pass through SSR.
  routeRules: {
    '/admin/**': { ssr: false },
    // Photo uploads: allow up to 16 MB and skip the HTML-in-body check (it's binary).
    '/api/admin/uploads': {
      security: {
        xssValidator: false,
        requestSizeLimiter: { maxRequestSizeInBytes: 16_000_000, maxUploadFileRequestInBytes: 16_000_000 },
      },
    },
    // Visitor forms with up to 3 photos (shrunk in the browser to ~0.5 MB each; the API caps each at 10 MB).
    '/api/public/review': { security: { xssValidator: false, requestSizeLimiter: { maxRequestSizeInBytes: 31_000_000, maxUploadFileRequestInBytes: 31_000_000 } } },
    '/api/public/report': { security: { xssValidator: false, requestSizeLimiter: { maxRequestSizeInBytes: 31_000_000, maxUploadFileRequestInBytes: 31_000_000 } } },
    '/api/admin/report': { security: { xssValidator: false, requestSizeLimiter: { maxRequestSizeInBytes: 31_000_000, maxUploadFileRequestInBytes: 31_000_000 } } },
    // Resend's webhook: signed JSON passed through untouched (the API verifies the signature on the exact bytes).
    '/api/public/inbound-email': { security: { xssValidator: false } },
  },

  // Phosphor duotone for UI, Simple Icons for brand logos; bundled locally, no icon CDN.
  icon: {
    mode: 'svg',
    serverBundle: { collections: ['ph', 'simple-icons', 'flag'] },
    clientBundle: { scan: true },
  },

  css: ['~/assets/css/main.css', '~/assets/css/menu.css'],

  // Components are named by file name only (components/admin/LocalizedField.vue → <LocalizedField>).
  components: [{ path: '~/components', pathPrefix: false }],

  runtimeConfig: {
    apiBase: 'http://localhost:5080', // NUXT_API_BASE; private network URL in production
    // Cloudflare Turnstile site key (NUXT_PUBLIC_TURNSTILE_SITE_KEY). The default is Cloudflare's always-pass test key.
    public: { siteUrl, turnstileSiteKey: '1x00000000000000000000AA' },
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
      // The site embeds Facebook/TikTok/Instagram posts, Google Maps and Turnstile in iframes, none of which
      // opt in to cross-origin isolation. nuxt-security turns COEP on in production builds only (dev never
      // sends it), so without this every embed works locally and is blocked live (NS_ERROR_DOM_COEP_FAILED).
      crossOriginEmbedderPolicy: 'unsafe-none',
      contentSecurityPolicy: {
        'img-src': ["'self'", 'data:', 'https:'],
        'frame-src': ["'self'", 'https://maps.google.com', 'https://www.google.com', 'https://challenges.cloudflare.com', 'https://www.facebook.com', 'https://www.tiktok.com', 'https://www.instagram.com', 'https://www.youtube-nocookie.com'],
        'script-src': ["'self'", 'https:', "'unsafe-inline'", "'strict-dynamic'", "'nonce-{{nonce}}'", 'https://challenges.cloudflare.com'],
        'connect-src': ["'self'", 'https://challenges.cloudflare.com'],
        'upgrade-insecure-requests': process.env.NODE_ENV === 'production',
      },
    },
  },

  robots: { disallow: ['/admin'] },
  sitemap: { exclude: ['/admin/**'] },
})
