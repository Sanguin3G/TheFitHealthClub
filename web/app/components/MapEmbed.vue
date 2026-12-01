<script setup lang="ts">
import type { Site } from '~/types/site'

// Google Maps only loads after a click: lighter page, nothing sent to Google until the visitor asks,
// and visitors who can't reach Google still get the address and map links.
const props = defineProps<{ site: Site }>()
const { t } = useI18n()
const localized = useLocalized()
const loaded = ref(false)
const links = useContactLinks(toRef(props, 'site'))
</script>

<template>
  <div class="map">
    <iframe
      v-if="loaded"
      :src="site.mapEmbedUrl"
      :title="t('contact.mapTitle')"
      loading="lazy"
      referrerpolicy="no-referrer-when-downgrade"
      allowfullscreen
    />
    <div v-else class="map__facade">
      <Icon name="ph:map-trifold-duotone" class="map__icon" />
      <p class="map__address">{{ localized(site.address) }}</p>
      <button type="button" class="btn" @click="loaded = true"><Icon name="ph:map-pin-duotone" /> {{ t('contact.showMap') }}</button>
      <p v-if="links" class="map__alt">
        <a :href="links.directions" target="_blank" rel="noopener">{{ t('visit.googleMaps') }}</a>
        <span aria-hidden="true">·</span>
        <a :href="links.appleMaps" target="_blank" rel="noopener">{{ t('visit.appleMaps') }}</a>
      </p>
    </div>
  </div>
</template>

<style scoped>
.map { border-radius: 6px; overflow: hidden; border: 1px solid var(--line); box-shadow: var(--shadow); aspect-ratio: 16 / 10; min-height: 18rem; background: var(--bg-alt); }
.map iframe { width: 100%; height: 100%; border: 0; display: block; }
.map__facade {
  height: 100%; display: grid; place-content: center; justify-items: center; gap: 0.85rem; padding: 1.5rem; text-align: center;
  background:
    radial-gradient(60% 50% at 50% 40%, var(--glow), transparent 70%),
    repeating-linear-gradient(0deg, transparent 0 27px, color-mix(in srgb, var(--line) 60%, transparent) 27px 28px),
    repeating-linear-gradient(90deg, transparent 0 27px, color-mix(in srgb, var(--line) 60%, transparent) 27px 28px),
    var(--bg-alt);
}
.map__icon { font-size: 2.5rem; color: var(--accent); }
.map__address { max-width: 34ch; }
.map__alt { display: flex; gap: 0.5rem; font-size: 0.85rem; }
</style>
