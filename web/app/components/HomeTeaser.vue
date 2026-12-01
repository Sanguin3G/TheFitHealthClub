<script setup lang="ts">
// One row on the home page: what a page holds, a small preview, and the way in.
const props = defineProps<{ page: NavPage, summary?: string }>()
const { t } = useI18n()
const localePath = useLocalePath()
const item = NAV_PAGES.find(p => p.name === props.page)!
const to = computed(() => localePath({ name: props.page }))
</script>

<template>
  <section class="section teaser">
    <div class="wrap">
      <div class="teaser__head">
        <div>
          <p class="section__label"><Icon :name="item.icon" /> {{ t(`nav.${page}`) }}</p>
          <h2 class="teaser__title">
            <NuxtLink :to="to">{{ t(`pages.${page}.title`) }}</NuxtLink>
          </h2>
          <p v-if="summary" class="muted teaser__summary">{{ summary }}</p>
        </div>
        <NuxtLink :to="to" class="teaser__more">{{ t('home.more') }} <Icon name="ph:arrow-right" /></NuxtLink>
      </div>
      <slot />
    </div>
  </section>
</template>

<style scoped>
.teaser__head { display: flex; flex-wrap: wrap; align-items: end; justify-content: space-between; gap: 0.75rem 2rem; margin-bottom: 1.5rem; }
.teaser__title { font-size: clamp(1.5rem, 4vw, 2.2rem); }
.teaser__title a { text-decoration: none; }
.teaser__title a:hover { text-decoration: underline; text-decoration-color: var(--accent); }
.teaser__summary { margin-top: 0.4rem; }
.teaser__more { display: inline-flex; align-items: center; gap: 0.35rem; white-space: nowrap; font-size: 0.95rem; }
</style>
