<script setup lang="ts">
import type { Site } from '~/types/site'

// Google map shown directly (lazy-loaded as it scrolls into view), with plain links underneath
// for visitors whose network can't reach Google Maps.
const props = defineProps<{ site: Site }>()
const { t } = useI18n()
const links = useContactLinks(toRef(props, 'site'))
</script>

<template>
  <figure class="map">
    <div class="map__frame">
      <iframe
        :src="site.mapEmbedUrl"
        :title="t('contact.mapTitle')"
        loading="lazy"
        referrerpolicy="no-referrer-when-downgrade"
        allowfullscreen
      />
    </div>
    <figcaption v-if="links" class="map__links">
      <a :href="links.directions" target="_blank" rel="noopener"><Icon name="ph:navigation-arrow-duotone" /> {{ t('visit.googleMaps') }}</a>
      <a :href="links.appleMaps" target="_blank" rel="noopener"><Icon name="ph:navigation-arrow-duotone" /> {{ t('visit.appleMaps') }}</a>
    </figcaption>
  </figure>
</template>

<style scoped>
.map { margin: 0; display: grid; gap: 0.6rem; }
.map__frame {
  aspect-ratio: 4 / 3; border-radius: 6px; overflow: hidden;
  border: 1px solid var(--line); border-top: 3px solid var(--accent); box-shadow: var(--shadow);
  background: var(--bg-alt);
}
.map__frame iframe { width: 100%; height: 100%; border: 0; display: block; }
.map__links { display: flex; flex-wrap: wrap; gap: 0.4rem 1.25rem; font-size: 0.9rem; }
.map__links a { display: inline-flex; align-items: center; gap: 0.35rem; }
@media (min-width: 1000px) { .map__frame { aspect-ratio: 1 / 1; } }
</style>
