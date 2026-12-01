<script setup lang="ts">
const { data: site } = useSite()
const localized = useLocalized()
const i18nHead = useLocaleHead()
const { public: { siteUrl } } = useRuntimeConfig()
const absolute = (path?: string | null) => (path ? new URL(path, siteUrl).href : undefined)

useHead(() => ({
  htmlAttrs: { lang: i18nHead.value.htmlAttrs?.lang },
  link: i18nHead.value.link,
  meta: i18nHead.value.meta,
  titleTemplate: (title?: string) => (title ? `${title} · The Fit Gym & Pilates` : 'The Fit Gym & Pilates'),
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
  </div>
</template>
