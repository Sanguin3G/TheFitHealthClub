<script setup lang="ts">
// Top of every inner page: icon + label, title, one short line. Sets the page <title> too.
const props = defineProps<{ page: NavPage }>()
const { t } = useI18n()
const item = NAV_PAGES.find(p => p.name === props.page)!

useSeoMeta({
  title: () => t(`pages.${props.page}.title`),
  description: () => t(`pages.${props.page}.lead`),
})
</script>

<template>
  <header class="intro">
    <div class="wrap">
      <p class="section__label"><Icon :name="item.icon" /> {{ t(`nav.${page}`) }}</p>
      <h1 class="intro__title">{{ t(`pages.${page}.title`) }}</h1>
      <p class="intro__lead muted">{{ t(`pages.${page}.lead`) }}</p>
    </div>
  </header>
</template>

<style scoped>
.intro {
  padding-block: clamp(2.5rem, 7vw, 4.5rem) 1.5rem;
  background: radial-gradient(90% 120% at 50% -40%, var(--glow), transparent 60%);
}
.intro__title { font-size: clamp(2rem, 5.5vw, 3.25rem); letter-spacing: -0.01em; }
.intro__lead { margin-top: 0.75rem; max-width: 55ch; font-size: 1.05rem; }
</style>
