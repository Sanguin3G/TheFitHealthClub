<script setup lang="ts">
import type { Site } from '~/types/site'

// `stacked`: details above hours (contact page, beside the map); otherwise side by side.
const props = defineProps<{ site: Site, stacked?: boolean }>()
const today = dayOf(vnToday())
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()
const links = useContactLinks(toRef(props, 'site'))
</script>

<template>
  <div v-if="links" :class="stacked ? 'stack' : 'columns'">
    <div class="visit">
      <p class="visit__row"><Icon name="ph:map-pin-duotone" size="1.3em" /><span>{{ localized(site.address) }}</span></p>
      <p class="visit__row"><Icon name="ph:phone-duotone" size="1.3em" /><a :href="links.call">{{ site.phone }}</a></p>
      <p class="visit__links">
        <a :href="links.directions" target="_blank" rel="noopener"><Icon name="ph:navigation-arrow-duotone" /> {{ t('visit.googleMaps') }}</a>
        <a :href="links.appleMaps" target="_blank" rel="noopener"><Icon name="ph:navigation-arrow-duotone" /> {{ t('visit.appleMaps') }}</a>
      </p>
      <p class="visit__links">
        <a :href="links.zalo" target="_blank" rel="noopener"><Icon name="simple-icons:zalo" size="1.5em" /> {{ t('contact.zalo') }}</a>
        <a v-if="links.messenger" :href="links.messenger" target="_blank" rel="noopener"><Icon name="simple-icons:messenger" /> {{ t('contact.messenger') }}</a>
        <a v-if="links.facebook" :href="links.facebook" target="_blank" rel="noopener"><Icon name="simple-icons:facebook" /> {{ t('contact.facebook') }}</a>
        <a v-if="links.tiktok" :href="links.tiktok" target="_blank" rel="noopener"><Icon name="simple-icons:tiktok" /> {{ t('contact.tiktok') }}</a>
      </p>
    </div>
    <div class="board">
      <h3 class="group__title"><Icon name="ph:clock-duotone" /> {{ t('visit.hours') }}</h3>
      <div v-for="h in site.openingHours" :key="h.day" class="leader" :class="{ 'is-today': h.day === today }">
        <span>{{ fmt.day(h.day) }}</span>
        <span class="leader__fill" aria-hidden="true" />
        <span :class="{ muted: !h.opens }">{{ h.opens ? `${fmt.hhmm(h.opens)}–${fmt.hhmm(h.closes)}` : t('visit.closed') }}</span>
      </div>
      <template v-if="site.specialHours.length">
        <h3 class="group__title special__title"><Icon name="ph:calendar-x-duotone" /> {{ t('visit.special') }}</h3>
        <div v-for="s in site.specialHours" :key="s.date" class="leader">
          <span>{{ fmt.day(dayOf(s.date)) }} {{ fmt.date(s.date) }}<span v-if="s.note" class="muted"> · {{ localized(s.note) }}</span></span>
          <span class="leader__fill" aria-hidden="true" />
          <span>{{ s.isClosed ? t('visit.closed') : `${fmt.hhmm(s.opens)}–${fmt.hhmm(s.closes)}` }}</span>
        </div>
      </template>
    </div>
  </div>
</template>

<style scoped>
.visit { display: grid; gap: 0.9rem; align-content: start; }
.visit__row { display: flex; gap: 0.6rem; align-items: flex-start; }
.visit__links { display: flex; flex-wrap: wrap; gap: 0.6rem 1.5rem; }
.visit__links a { display: inline-flex; align-items: center; gap: 0.35rem; }
.special__title { margin-top: 1.25rem; }
.stack { display: grid; gap: 1.75rem; align-content: start; }
.is-today { font-weight: 600; }
.is-today > :first-child::after { content: ' •'; color: var(--accent); }
</style>
