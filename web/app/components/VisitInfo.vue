<script setup lang="ts">
import type { ContactChannel, Site } from '~/types/site'

// Two boards: how to reach us (address · phones & Zalo · social pages) and opening hours.
// `stacked`: one above the other (contact page, beside the map). `directions`: show a directions link
// under the address (the contact page has the map instead).
const props = defineProps<{ site: Site, stacked?: boolean, directions?: boolean }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()
const links = useContactLinks(toRef(props, 'site'))
const today = dayOf(vnToday())

const reach = computed(() => props.site.contacts.filter(c => CONTACT_KINDS[c.kind].group === 'reach'))
const social = computed(() => props.site.contacts.filter(c => CONTACT_KINDS[c.kind].group === 'social'))
const label = (c: ContactChannel) => localized(c.label) || t(`contact.kinds.${c.kind}`)
</script>

<template>
  <div :class="stacked ? 'stack' : 'columns'">
    <div class="board reach">
      <section class="reach__block">
        <h3 class="group__title"><Icon name="ph:map-pin-duotone" /> {{ t('visit.address') }}</h3>
        <p>{{ localized(site.address) }}</p>
        <a v-if="directions && links" :href="links.directions" target="_blank" rel="noopener" class="reach__directions">
          <Icon name="ph:navigation-arrow-duotone" /> {{ t('contact.directions') }}
        </a>
      </section>

      <section v-if="reach.length" class="reach__block">
        <h3 class="group__title"><Icon name="ph:address-book-duotone" /> {{ t('visit.reach') }}</h3>
        <ul class="rows">
          <li v-for="(c, i) in reach" :key="i">
            <Icon :name="CONTACT_KINDS[c.kind].icon" :size="c.kind === 'Zalo' ? '1.5em' : '1.15em'" class="rows__icon" />
            <span class="rows__label muted">{{ label(c) }}</span>
            <a v-if="contactHref(c)" :href="contactHref(c)!" :target="c.kind === 'Phone' || c.kind === 'Email' ? undefined : '_blank'" rel="noopener" class="rows__value">{{ contactDisplay(c) }}</a>
            <span v-else class="rows__value">{{ contactDisplay(c) }}</span>
          </li>
        </ul>
      </section>

      <section v-if="social.length" class="reach__block">
        <h3 class="group__title"><Icon name="ph:share-network-duotone" /> {{ t('visit.social') }}</h3>
        <ul class="socials">
          <li v-for="(c, i) in social" :key="i">
            <a :href="contactHref(c)!" target="_blank" rel="noopener"><Icon :name="CONTACT_KINDS[c.kind].icon" /> {{ label(c) }}</a>
          </li>
        </ul>
      </section>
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
.stack { display: grid; gap: 1.5rem; align-content: start; }
.reach { display: grid; gap: 0; padding-bottom: 1rem; }
.reach__block { padding-block: 0.9rem; }
.reach__block:first-child { padding-top: 0; }
.reach__block + .reach__block { border-top: 1px solid var(--line); }
.reach__block .group__title { margin-bottom: 0.5rem; }
.reach__directions { display: inline-flex; align-items: center; gap: 0.35rem; margin-top: 0.5rem; font-size: 0.9rem; }

/* One contact per row: icon · label · value, aligned in columns. */
.rows { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: 1.75rem auto 1fr; gap: 0.55rem 0.5rem; align-items: center; }
.rows li { display: contents; }
.rows__icon { justify-self: center; color: var(--accent); }
.rows__label { font-size: 0.9rem; }
.rows__value { justify-self: end; font-variant-numeric: tabular-nums; font-weight: 500; white-space: nowrap; }

.socials { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 0.5rem 1.25rem; }
.socials a { display: inline-flex; align-items: center; gap: 0.4rem; }

.special__title { margin-top: 1.25rem; }
.is-today { font-weight: 600; }
.is-today > :first-child::after { content: ' •'; color: var(--accent); }

@media (max-width: 420px) {
  .rows { grid-template-columns: 1.75rem 1fr; }
  .rows__value { grid-column: 2; justify-self: start; margin-top: -0.4rem; }
}
</style>
