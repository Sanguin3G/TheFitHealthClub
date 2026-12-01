<script setup lang="ts">
import type { Plan, Service } from '~/types/site'

// One service: who it's for, what's included, the first visit, its plans, and one way to ask.
const props = defineProps<{ service: Service }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()
const ask = useAsk()
const { data: site } = useSite()
const links = useContactLinks(site)

const sessions = (p: Plan) => (p.sessions == null ? t('pricing.unlimited') : t('pricing.sessions', { n: p.sessions }))
const validity = (p: Plan) => {
  if (p.validityDays == null) return '—'
  return p.validityDays % 30 === 0 ? t('pricing.months', { n: p.validityDays / 30 }) : t('pricing.days', { n: p.validityDays })
}
// "Save 15%": per-visit price against the dearest per-visit plan of this service.
const perVisit = (p: Plan) => (p.priceVnd != null && p.sessions ? p.priceVnd / p.sessions : null)
const savings = (p: Plan) => {
  const all = props.service.plans.map(perVisit).filter((v): v is number => v != null)
  const mine = perVisit(p)
  if (mine == null || all.length < 2) return 0
  const pct = Math.round((1 - mine / Math.max(...all)) * 100)
  return pct >= 5 ? pct : 0
}

// Zalo has no pre-filled text, so the message is copied first, then Zalo opens.
const copied = ref(false)
async function zalo() {
  try {
    await navigator.clipboard.writeText(t('pricing.zaloMessage', { topic: localized(props.service.name) }))
    copied.value = true
    setTimeout(() => { copied.value = false }, 4000)
  }
  catch { /* clipboard blocked: Zalo still opens */ }
  window.open(links.value?.zalo, '_blank', 'noopener')
}
</script>

<template>
  <div class="panel">
    <p class="panel__lead">{{ localized(service.description) }}</p>

    <dl v-if="service.audience || service.includes.length || service.firstSession" class="facts">
      <div v-if="service.audience">
        <dt><Icon name="ph:user-focus-duotone" /> {{ t('pricing.audience') }}</dt>
        <dd>{{ localized(service.audience) }}</dd>
      </div>
      <div v-if="service.includes.length">
        <dt><Icon name="ph:list-checks-duotone" /> {{ t('pricing.includes') }}</dt>
        <dd><ul class="ticks"><li v-for="(x, i) in service.includes" :key="i">{{ localized(x) }}</li></ul></dd>
      </div>
      <div v-if="service.firstSession">
        <dt><Icon name="ph:door-open-duotone" /> {{ t('pricing.firstSession') }}</dt>
        <dd>{{ localized(service.firstSession) }}</dd>
      </div>
    </dl>

    <table class="plans">
      <thead>
        <tr>
          <th scope="col">{{ t('pricing.plan') }}</th>
          <th scope="col">{{ t('pricing.sessionsCol') }}</th>
          <th scope="col">{{ t('pricing.validityCol') }}</th>
          <th scope="col" class="num">{{ t('pricing.priceCol') }}</th>
          <th scope="col" class="num">{{ t('pricing.perSessionCol') }}</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="p in service.plans" :key="p.id" :class="{ 'is-highlight': p.isHighlighted }">
          <th scope="row" :data-label="t('pricing.plan')">
            {{ localized(p.name) }}
            <span v-if="p.isHighlighted" class="tag"><Icon name="ph:star-duotone" /> {{ t('pricing.popular') }}</span>
            <span v-if="p.note" class="muted plan__note">{{ localized(p.note) }}</span>
          </th>
          <td :data-label="t('pricing.sessionsCol')">{{ sessions(p) }}</td>
          <td :data-label="t('pricing.validityCol')">{{ validity(p) }}</td>
          <td :data-label="t('pricing.priceCol')" class="num price">
            <s v-if="p.regularPriceVnd" class="muted">{{ fmt.price(p.regularPriceVnd) }}</s>
            <strong>{{ fmt.price(p.priceVnd) }}</strong>
            <span v-if="p.promoUntil" class="promo">{{ t('pricing.until', { date: fmt.date(p.promoUntil) }) }}</span>
          </td>
          <td :data-label="t('pricing.perSessionCol')" class="num muted">
            <template v-if="p.perSessionVnd">{{ fmt.price(p.perSessionVnd) }}</template>
            <template v-else-if="p.perMonthVnd">{{ t('pricing.perMonth', { price: fmt.price(p.perMonthVnd) }) }}</template>
            <template v-else-if="p.priceVnd != null && p.validityDays === 1">{{ t('pricing.perDay', { price: fmt.price(p.priceVnd) }) }}</template>
            <template v-else>—</template>
            <span v-if="savings(p)" class="save">{{ t('pricing.save', { n: savings(p) }) }}</span>
          </td>
        </tr>
      </tbody>
    </table>

    <div class="asks">
      <button type="button" class="btn" @click="ask.open(localized(service.name))"><Icon name="ph:chat-circle-text-duotone" /> {{ t('pricing.ask') }}</button>
      <button v-if="links" type="button" class="asks__zalo" @click="zalo"><Icon name="simple-icons:zalo" size="1.4em" /> {{ t('pricing.askZalo') }}</button>
      <Transition name="fade"><span v-if="copied" class="muted asks__note" role="status">{{ t('pricing.zaloCopied') }}</span></Transition>
    </div>
  </div>
</template>

<style scoped>
.panel { display: grid; gap: 1.25rem; }
.panel__lead { font-size: 1.05rem; max-width: 60ch; }
.facts { display: grid; gap: 1rem; margin: 0; }
@media (min-width: 768px) { .facts { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 1.5rem; } }
.facts dt { display: flex; align-items: center; gap: 0.35rem; font-size: 0.75rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--accent); font-weight: 600; margin-bottom: 0.25rem; }
.facts dd { margin: 0; font-size: 0.95rem; }
.ticks { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.2rem; }
.ticks li::before { content: '✓'; color: var(--accent); margin-right: 0.45rem; font-weight: 600; }

.plans { width: 100%; border-collapse: collapse; font-size: 0.95rem; border: 1px solid var(--line); border-radius: 6px; }
.plans th, .plans td { padding: 0.75rem 1rem; text-align: left; border-bottom: 1px solid var(--line); vertical-align: top; }
.plans thead th { font-size: 0.72rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); font-weight: 600; background: var(--bg-alt); }
.plans tbody tr:last-child > * { border-bottom: 0; }
.plans tbody th { font-weight: 600; }
.plans .num { text-align: right; white-space: nowrap; font-variant-numeric: tabular-nums; }
.is-highlight { background: color-mix(in srgb, var(--accent) 7%, transparent); }
.is-highlight > th { box-shadow: 3px 0 0 var(--accent) inset; }
.tag { display: inline-flex; align-items: center; gap: 0.25rem; margin-left: 0.5rem; font-size: 0.75rem; font-weight: 500; color: var(--accent); }
.plan__note { display: block; font-weight: 400; font-size: 0.85rem; margin-top: 0.2rem; }
.price s { display: block; font-size: 0.85rem; }
.promo { display: block; font-size: 0.75rem; color: var(--accent); }
.save { display: block; font-size: 0.75rem; font-weight: 600; color: #2d7a55; }
html.dark .save { color: #7fc8a0; }

.asks { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1.25rem; }
.asks__zalo { display: inline-flex; align-items: center; gap: 0.35rem; font: inherit; font-size: 0.92rem; color: var(--text); background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--accent); text-underline-offset: 0.2em; }
.asks__note { font-size: 0.85rem; }
.fade-enter-active, .fade-leave-active { transition: opacity 0.2s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }

@media (max-width: 639px) {
  .plans thead { display: none; }
  .plans, .plans tbody, .plans tr, .plans th, .plans td { display: block; }
  .plans tr { padding: 0.6rem 0; border-bottom: 1px solid var(--line); }
  .plans tr:last-child { border-bottom: 0; }
  .plans th, .plans td { border: 0; padding: 0.25rem 0.85rem; }
  .plans tbody th { font-size: 1.05rem; padding-top: 0.5rem; }
  .plans td { display: flex; justify-content: space-between; gap: 1rem; text-align: right; }
  .plans td::before { content: attr(data-label); color: var(--muted); font-size: 0.85rem; text-align: left; }
  .price s, .promo, .save { display: inline; margin-left: 0.4rem; }
}
</style>
