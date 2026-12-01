<script setup lang="ts">
const { data: site } = useSite()
const localized = useLocalized()
const i18nHead = useLocaleHead()

useHead(() => ({
  htmlAttrs: { lang: i18nHead.value.htmlAttrs?.lang },
  link: i18nHead.value.link,
  meta: i18nHead.value.meta,
  titleTemplate: (title?: string) => (title ? `${title} · The Fit Gym & Pilates` : 'The Fit Gym & Pilates'),
}))

useSeoMeta({ description: () => localized(site.value?.tagline) })
</script>

<template>
  <div>
    <a href="#main" class="sr-only">Skip to content</a>
    <SiteHeader />
    <main id="main">
      <slot />
    </main>
    <SiteFooter />
    <ContactDock />
  </div>
</template>
