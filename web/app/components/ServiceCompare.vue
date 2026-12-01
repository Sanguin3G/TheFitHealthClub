<script setup lang="ts">
import type { Goal, Service } from '~/types/site'

// All services side by side. Clicking a name opens that service's tab.
const props = defineProps<{ services: Service[], goal: Goal | null }>()
const emit = defineEmits<{ open: [id: number] }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const fits = (s: Service) => props.goal?.serviceIds.includes(s.id) ?? false
const fromPrice = (s: Service) => {
  const priced = s.plans.filter(p => p.priceVnd != null)
  if (!priced.length) return t('prices.contact')
  const dayPass = priced.find(p => p.validityDays === 1 && p.sessions === 1)
  const monthly = priced.map(p => p.perMonthVnd).filter((v): v is number => v != null)
  if (dayPass && !monthly.length) return t('pricing.perDay', { price: fmt.price(dayPass.priceVnd) })
  if (monthly.length) return t('pricing.perMonth', { price: fmt.price(Math.min(...monthly)) })
  return fmt.price(Math.min(...priced.map(p => p.priceVnd!)))
}
</script>

<template>
  <table class="compare">
    <caption class="sr-only">{{ t('pricing.compareTitle') }}</caption>
    <thead>
      <tr>
        <th scope="col">{{ t('pricing.service') }}</th>
        <th scope="col">{{ t('pricing.format') }}</th>
        <th scope="col" class="c">{{ t('pricing.coach') }}</th>
        <th scope="col">{{ t('pricing.intensity') }}</th>
        <th scope="col" class="num">{{ t('pricing.startsAt') }}</th>
      </tr>
    </thead>
    <tbody>
      <tr v-for="s in services" :key="s.id" :class="{ 'is-fit': fits(s), 'is-dim': goal && !fits(s) }">
        <th scope="row">
          <button type="button" class="compare__name" @click="emit('open', s.id)"><Icon :name="s.icon" /> {{ localized(s.name) }}</button>
          <span v-if="fits(s)" class="fit"><Icon name="ph:check-circle-duotone" /> {{ t('pricing.fits') }}</span>
        </th>
        <td :data-label="t('pricing.format')">{{ s.format ? localized(s.format) : '—' }}</td>
        <td :data-label="t('pricing.coach')" class="c">
          <Icon v-if="s.withCoach" name="ph:check-bold" class="yes" :aria-label="t('pricing.yes')" />
          <span v-else class="muted">—</span>
        </td>
        <td :data-label="t('pricing.intensity')">
          <span v-if="s.intensity" class="meter">
            <i v-for="n in 3" :key="n" :class="{ on: n <= s.intensity }" />
            <span class="meter__label">{{ t(`pricing.levels.${s.intensity - 1}`) }}</span>
          </span>
          <span v-else class="muted">—</span>
        </td>
        <td :data-label="t('pricing.startsAt')" class="num"><strong>{{ fromPrice(s) }}</strong></td>
      </tr>
    </tbody>
  </table>
</template>

<style scoped>
.compare { width: 100%; border-collapse: collapse; font-size: 0.93rem; }
.compare th, .compare td { padding: 0.7rem 0.9rem; text-align: left; border-bottom: 1px solid var(--line); vertical-align: middle; }
.compare thead th { font-size: 0.72rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); font-weight: 600; }
.compare tbody tr:last-child > * { border-bottom: 0; }
.compare .num { text-align: right; white-space: nowrap; font-variant-numeric: tabular-nums; }
.compare .c { text-align: center; }
.compare__name { display: inline-flex; align-items: center; gap: 0.4rem; font: inherit; font-weight: 600; color: var(--text); background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--line); text-underline-offset: 0.2em; }
.compare__name:hover { text-decoration-color: var(--accent); }
.compare tbody tr { transition: opacity 0.25s ease, background 0.25s ease; }
.is-fit { background: color-mix(in srgb, var(--accent) 9%, transparent); }
.is-dim { opacity: 0.5; }
.fit { display: inline-flex; align-items: center; gap: 0.2rem; margin-left: 0.5rem; font-size: 0.75rem; color: var(--accent); font-weight: 500; }
.yes { color: var(--brand-hi); font-size: 1.1rem; }
html.dark .yes { color: var(--accent); }
.meter { display: inline-flex; align-items: center; gap: 3px; }
.meter i { width: 0.9rem; height: 0.4rem; border-radius: 2px; background: var(--line); }
.meter i.on { background: var(--accent); }
.meter__label { margin-left: 0.4rem; font-size: 0.82rem; color: var(--muted); }

@media (max-width: 639px) {
  .compare thead { display: none; }
  .compare, .compare tbody, .compare tr, .compare th, .compare td { display: block; }
  .compare tr { padding: 0.5rem 0; border-bottom: 1px solid var(--line); }
  .compare tr:last-child { border-bottom: 0; }
  .compare th, .compare td { border: 0; padding: 0.2rem 0; }
  .compare td { display: flex; justify-content: space-between; align-items: center; gap: 1rem; }
  .compare td::before { content: attr(data-label); color: var(--muted); font-size: 0.85rem; }
}
</style>
