<script setup lang="ts">
import type { Media } from '~/types/site'

// "Khoảnh khắc tập luyện": tall photos of the coaches training, shown whole (4:5) in one swipeable row.
// Photos come from Thư viện ảnh → Khoảnh khắc tập luyện; the strip hides itself when there are none.
const props = defineProps<{ gallery: Media[], home?: boolean }>()
const { t } = useI18n()
const localized = useLocalized()
const localePath = useLocalePath()

const photos = computed(() => props.gallery.filter(m => m.category === 'Moments'))

const root = ref<HTMLElement>()
usePhotoLightbox(root)
</script>

<template>
  <section v-if="photos.length" class="moments" :class="{ 'section moments--home': home }">
    <div :class="{ wrap: home }">
      <div v-if="home" class="moments__head">
        <div>
          <p class="section__label"><Icon name="ph:camera-duotone" /> {{ t('gallery.Moments') }}</p>
          <h2 class="moments__title">{{ t('moments.title') }}</h2>
        </div>
        <NuxtLink :to="localePath({ name: 'coaches' })" class="moments__more">{{ t('moments.meetCoaches') }} <Icon name="ph:arrow-right" /></NuxtLink>
      </div>
      <h2 v-else class="group__title">{{ t('gallery.Moments') }}</h2>

      <div ref="root" class="moments__row" tabindex="0" :aria-label="t('gallery.Moments')">
        <a
          v-for="m in photos"
          :key="m.id"
          :href="m.url"
          :data-pswp-width="m.width"
          :data-pswp-height="m.height"
          target="_blank"
          class="moments__shot"
          :aria-label="t('lightbox.open', { name: localized(m.alt) || t('gallery.Moments') })"
        >
          <img :src="m.url" :alt="localized(m.alt)" :width="m.width" :height="m.height" loading="lazy" decoding="async">
        </a>
      </div>
    </div>
  </section>
</template>

<style scoped>
.moments__head { display: flex; flex-wrap: wrap; align-items: end; justify-content: space-between; gap: 0.75rem 2rem; margin-bottom: 1.5rem; }
.moments__title { font-size: clamp(1.5rem, 4vw, 2.2rem); }
.moments__more { display: inline-flex; align-items: center; gap: 0.35rem; white-space: nowrap; font-size: 0.95rem; }

/* One row; the next photo peeks in at the edge, which says "swipe" without arrows. */
.moments__row {
  display: grid; grid-auto-flow: column; grid-auto-columns: min(62vw, 15rem); gap: 0.6rem;
  overflow-x: auto; overscroll-behavior-x: contain; scroll-snap-type: x mandatory;
  padding-bottom: 0.5rem; scrollbar-width: thin;
}
.moments__shot { scroll-snap-align: start; display: block; border-radius: 4px; overflow: hidden; background: var(--bg-alt); }
.moments__shot img {
  display: block; width: 100%; height: auto; aspect-ratio: 4 / 5; object-fit: cover; object-position: 50% 30%;
  transition: transform 0.35s ease;
}
.moments__shot:hover img { transform: scale(1.03); }
.moments__row:focus-visible { outline: 2px solid var(--accent); outline-offset: 4px; }

@media (min-width: 768px) {
  /* Five across on computers; more than five keeps scrolling sideways. */
  .moments__row { grid-auto-columns: calc((100% - 4 * 0.9rem) / 5); gap: 0.9rem; }
}
@media (prefers-reduced-motion: reduce) { .moments__shot img { transition: none; } }
</style>
