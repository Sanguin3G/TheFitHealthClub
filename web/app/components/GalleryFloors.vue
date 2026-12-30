<script setup lang="ts">
import type { Media, MediaCategory } from '~/types/site'

// "Two floors, two moods": gym band always dark, Pilates band always light.
const props = defineProps<{ gallery: Media[] }>()
const { t } = useI18n()
const localized = useLocalized()

const order: MediaCategory[] = ['Gym', 'Pilates', 'Space', 'Team']
const groups = computed(() =>
  order
    .map(c => ({ category: c, items: props.gallery.filter(m => m.category === c) }))
    .filter(g => g.items.length))
const expanded = reactive<Partial<Record<MediaCategory, boolean>>>({})

// Tall photos of the rooms have their subject on the floor or a table, so the crop keeps the lower part.
// Photos of people keep the middle: a lower crop would cut off heads.
const isTall = (m: Media) => m.height > m.width && m.category !== 'Team'

const root = ref<HTMLElement>()
usePhotoLightbox(root)
</script>

<template>
  <div ref="root" class="floors">
    <section v-for="group in groups" :key="group.category" class="floor" :class="`floor--${group.category.toLowerCase()}`">
      <h2 class="group__title">{{ t(`gallery.${group.category}`) }}</h2>
      <div class="floor__grid" :class="{ 'floor__grid--single': group.items.length === 1 }">
        <figure v-for="(m, i) in group.items.slice(0, 3)" :key="m.id" class="shot" :class="{ 'shot--lead': i === 0, 'shot--tall': isTall(m) }">
          <a :href="m.url" :data-pswp-width="m.width" :data-pswp-height="m.height" target="_blank" class="shot__link" :aria-label="t('lightbox.open', { name: localized(m.alt) })">
            <img :src="m.url" :alt="localized(m.alt)" :width="m.width" :height="m.height" loading="lazy" decoding="async">
          </a>
          <figcaption class="muted">{{ localized(m.alt) }}</figcaption>
        </figure>
      </div>
      <template v-if="group.items.length > 3">
        <div v-show="expanded[group.category]" class="floor__more">
          <figure v-for="m in group.items.slice(3)" :key="m.id" class="shot" :class="{ 'shot--tall': isTall(m) }">
            <a :href="m.url" :data-pswp-width="m.width" :data-pswp-height="m.height" target="_blank" class="shot__link" :aria-label="t('lightbox.open', { name: localized(m.alt) })">
            <img :src="m.url" :alt="localized(m.alt)" :width="m.width" :height="m.height" loading="lazy" decoding="async">
          </a>
            <figcaption class="muted">{{ localized(m.alt) }}</figcaption>
          </figure>
        </div>
        <button type="button" class="floor__toggle" :aria-expanded="!!expanded[group.category]" @click="expanded[group.category] = !expanded[group.category]">
          <Icon :name="expanded[group.category] ? 'ph:caret-up' : 'ph:images-duotone'" />
          {{ expanded[group.category] ? t('gallery.less') : t('gallery.all', { n: group.items.length }) }}
        </button>
      </template>
    </section>
  </div>
</template>

<style scoped>
.floors { display: grid; gap: 1.5rem; }
.floor { margin-inline: calc(var(--gutter) * -1); padding: 1.5rem var(--gutter) 1.75rem; border-radius: var(--radius); }
.floor--gym {
  --text: #ece8e0; --muted: #a39f96; --accent: #d0ab70; --line: #2c3330; --bg-alt: #1c221f;
  background: radial-gradient(100% 40% at 50% 0, rgb(214 170 98 / 0.16), transparent 70%), #121614;
  color: var(--text);
}
.floor--pilates {
  --text: #1b1f1c; --muted: #5f5c55; --accent: #8a6a3f; --line: #d4cdbf; --bg-alt: #e6dfd2;
  background: linear-gradient(180deg, #f6f2ea, #ece6da);
  color: var(--text);
}
.floor__grid { display: grid; gap: 0.75rem; grid-template-columns: repeat(2, minmax(0, 1fr)); }
.shot { margin: 0; display: flex; flex-direction: column; min-height: 0; }
.shot img {
  width: 100%; height: auto; aspect-ratio: 4 / 3; object-fit: cover; border-radius: 4px;
  box-shadow: 0 1px 2px rgb(0 0 0 / 0.25), 0 10px 24px -14px rgb(0 0 0 / 0.6);
}
.shot--tall img { object-position: 50% 75%; }
.shot__link { display: block; flex: 1; min-height: 0; cursor: zoom-in; border-radius: 4px; }
.shot__link img { transition: transform 0.25s ease, filter 0.25s ease; }
.shot__link:hover img { filter: brightness(1.06); transform: translateY(-2px); }
.shot figcaption { font-size: 0.8rem; margin-top: 0.4rem; }
.shot--lead { grid-column: 1 / -1; }
.shot--lead img { aspect-ratio: 16 / 10; }
.floor__more { display: grid; gap: 0.75rem; grid-template-columns: repeat(2, minmax(0, 1fr)); margin-top: 0.75rem; }
.floor__more .shot img { height: auto; aspect-ratio: 4 / 3; }

/* A text action, not a boxed button: it reveals more of the same content. */
.floor__toggle {
  display: inline-flex; align-items: center; gap: 0.4rem; margin-top: 1rem; padding: 0.3rem 0;
  font: inherit; font-size: 0.9rem; color: var(--text); cursor: pointer;
  background: none; border: 0; text-decoration: underline; text-decoration-color: var(--accent); text-underline-offset: 0.25em;
}
.floor__toggle:hover { text-decoration-thickness: 2px; }

@media (min-width: 768px) {
  .floor { margin-inline: 0; padding: 2rem; }
  .floor__grid { grid-template-columns: 2fr 1fr; grid-auto-rows: 15rem; }
  .floor__grid--single { grid-template-columns: 1fr; grid-auto-rows: 26rem; }
  .shot img { flex: 1; min-height: 0; height: 100%; aspect-ratio: auto; }
  .shot--lead { grid-column: 1; grid-row: span 2; }
  .floor__grid--single .shot--lead { grid-row: span 1; }
  .shot:nth-child(2):last-child { grid-row: span 2; }
  .floor__more { grid-template-columns: repeat(3, minmax(0, 1fr)); }
  .floor__more .shot img { flex: none; height: auto; aspect-ratio: 4 / 3; }
}
</style>
