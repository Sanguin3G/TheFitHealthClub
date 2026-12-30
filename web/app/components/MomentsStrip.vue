<script setup lang="ts">
import type { Media } from '~/types/site'

// "Khoảnh khắc tập luyện": tall photos of the coaches training, shown whole (4:5) in one row to swipe, or to move
// with the arrows on computers. "Xem tất cả" opens the row into a grid, like the floors in GalleryFloors.
// Photos come from Thư viện ảnh → Khoảnh khắc tập luyện; the strip hides itself when there are none.
const props = defineProps<{ gallery: Media[], home?: boolean }>()
const { t } = useI18n()
const localized = useLocalized()
const localePath = useLocalePath()

const photos = computed(() => props.gallery.filter(m => m.category === 'Moments'))

const root = ref<HTMLElement>()
const rowId = useId()
usePhotoLightbox(root)

const expanded = ref(false)
const { arrivedState, measure } = useScroll(root)
useResizeObserver(root, () => measure())
watch(expanded, () => nextTick(measure))

function move(direction: 1 | -1) {
  const e = root.value
  e?.scrollBy({ left: direction * e.clientWidth * 0.8, behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' })
}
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

      <div class="moments__box">
        <div :id="rowId" ref="root" class="moments__row" :class="{ 'moments__row--all': expanded }" tabindex="0" role="group" :aria-label="t('gallery.Moments')">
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
        <button v-if="!arrivedState.left" type="button" class="moments__arrow" :aria-label="t('lightbox.prev')" @click="move(-1)"><Icon name="ph:caret-left-bold" /></button>
        <button v-if="!arrivedState.right" type="button" class="moments__arrow moments__arrow--next" :aria-label="t('lightbox.next')" @click="move(1)"><Icon name="ph:caret-right-bold" /></button>
      </div>
      <button v-if="photos.length > 5" type="button" class="moments__toggle" :aria-expanded="expanded" :aria-controls="rowId" @click="expanded = !expanded">
        <Icon :name="expanded ? 'ph:caret-up' : 'ph:images-duotone'" />
        {{ expanded ? t('gallery.less') : t('gallery.all', { n: photos.length }) }}
      </button>
    </div>
  </section>
</template>

<style scoped>
/* Without this the row stretches any grid it sits in: the page was 2000px wide on phones. */
.moments { min-width: 0; }
.moments__head { display: flex; flex-wrap: wrap; align-items: end; justify-content: space-between; gap: 0.75rem 2rem; margin-bottom: 1.5rem; }
.moments__title { font-size: clamp(1.5rem, 4vw, 2.2rem); }
.moments__more { display: inline-flex; align-items: center; gap: 0.35rem; white-space: nowrap; font-size: 0.95rem; }

/* One row. On phones the next photo peeks in at the edge, which says "swipe" without arrows. */
.moments__row {
  display: grid; grid-auto-flow: column; grid-auto-columns: min(62vw, 15rem); gap: 0.6rem;
  overflow-x: auto; overscroll-behavior-x: contain; scroll-snap-type: x mandatory;
  scrollbar-width: none;
}
.moments__shot { scroll-snap-align: start; display: block; border-radius: 4px; overflow: hidden; background: var(--bg-alt); }
.moments__shot img {
  display: block; width: 100%; height: auto; aspect-ratio: 4 / 5; object-fit: cover; object-position: 50% 30%;
  transition: transform 0.35s ease;
}
.moments__shot:hover img { transform: scale(1.03); }
.moments__row:focus-visible { outline: 2px solid var(--accent); outline-offset: 4px; }

.moments__row--all { grid-auto-flow: row; grid-auto-columns: auto; grid-template-columns: repeat(2, minmax(0, 1fr)); overflow: visible; }

.moments__box { position: relative; }
.moments__arrow {
  display: none; position: absolute; left: 0.6rem; top: 50%; transform: translateY(-50%); place-items: center;
  width: 2.75rem; height: 2.75rem; border: 1px solid var(--line); border-radius: 50%; background: var(--bg); color: var(--text); font-size: 1.1rem; cursor: pointer;
  box-shadow: 0 8px 20px -10px rgb(0 0 0 / 0.6);
}
.moments__arrow--next { left: auto; right: 0.6rem; }
.moments__arrow:hover { border-color: var(--accent); }

/* The same text action as under each floor's photos. */
.moments__toggle {
  display: inline-flex; align-items: center; gap: 0.4rem; margin-top: 0.75rem; padding: 0.3rem 0;
  font: inherit; font-size: 0.9rem; color: var(--text); cursor: pointer;
  background: none; border: 0; text-decoration: underline; text-decoration-color: var(--accent); text-underline-offset: 0.25em;
}
.moments__toggle:hover { text-decoration-thickness: 2px; }

@media (min-width: 768px) {
  .moments__arrow { display: grid; }
  /* Five across on computers; the arrows move to the rest. */
  .moments__row { grid-auto-columns: calc((100% - 4 * 0.9rem) / 5); gap: 0.9rem; }
  .moments__row--all { grid-auto-columns: auto; grid-template-columns: repeat(5, minmax(0, 1fr)); }
}
@media (prefers-reduced-motion: reduce) { .moments__shot img { transition: none; } }
</style>
