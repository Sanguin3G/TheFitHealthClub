<script setup lang="ts">
const { data: site, error } = await useSite()
// No content at all (API down or restarting): show the friendly error page instead of an empty page.
if (error.value && !site.value) {
  throw createError({ statusCode: 503, statusMessage: 'Site content unavailable', data: { code: (error.value.data as { code?: string } | undefined)?.code, cause: error.value.message }, fatal: true })
}
const localized = useLocalized()
const i18nHead = useLocaleHead()
const { public: { siteUrl } } = useRuntimeConfig()
const absolute = (path?: string | null) => (path ? new URL(path, siteUrl).href : undefined)

useHead(() => ({
  htmlAttrs: { lang: i18nHead.value.htmlAttrs?.lang },
  link: i18nHead.value.link,
  meta: i18nHead.value.meta,
  titleTemplate: (title?: string) => {
    const brand = site.value?.brandName?.trim() || 'The Fit Gym & Pilates'
    return title ? `${title} · ${brand}` : brand
  },
}))

// Favicon follows the owner's logo, so changing the logo in admin changes it everywhere.
useHead(() => ({
  link: site.value?.logoUrl
    ? [
        { rel: 'icon', type: 'image/webp', href: site.value.logoUrl },
        { rel: 'apple-touch-icon', href: site.value.logoUrl },
      ]
    : [],
}))

useSeoMeta({
  description: () => localized(site.value?.tagline),
  ogSiteName: () => site.value?.brandName,
  ogImage: () => absolute(site.value?.shareImageUrl),
  twitterCard: 'summary_large_image',
})
</script>

<template>
  <div>
    <a href="#main" class="sr-only">Skip to content</a>
    <SiteHeader />
    <AnnouncementBar />
    <main id="main">
      <slot />
    </main>
    <SiteFooter />
    <ContactDock />
    <AskDialog />
    <ReportDialog />
  </div>
</template>
