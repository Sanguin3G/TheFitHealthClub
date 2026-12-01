<script setup lang="ts">
import type { Plan, Service } from '~/types/site'

// Full page: one table per service. `compact` (home): one line per service with its starting price.
const props = defineProps<{ services: Service[], compact?: boolean }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const sessions = (p: Plan) => (p.sessions == null ? t('pricing.unlimited') : t('pricing.sessions', { n: p.sessions }))
const validity = (p: Plan) => {
  if (p.validityDays == null) return '—'
  return p.validityDays % 30 === 0 ? t('pricing.months', { n: p.validityDays / 30 }) : t('pricing.days', { n: p.validityDays })
}
const fromPrice = (s: Service) => {
  const prices = s.plans.map(p => p.priceVnd).filter((v): v is number => v != null)
  return prices.length ? t('pricing.from', { price: fmt.price(Math.min(...prices)) }) : t('prices.contact')
}
const visible = computed(() => props.services.filter(s => s.plans.length))

// "Save 15%": per-session price compared with the dearest per-session plan of the same service.
const perVisit = (p: Plan) => (p.priceVnd != null && p.sessions ? p.priceVnd / p.sessions : null)
const savings = (s: Service, p: Plan) => {
  const all = s.plans.map(perVisit).filter((v): v is number => v != null)
  const mine = perVisit(p)
  if (mine == null || all.length < 2) return 0
  const pct = Math.round((1 - mine / Math.max(...all)) * 100)
  return pct >= 5 ? pct : 0
}

// Ways to ask: the form, Zalo (no pre-filled text there, so the message is copied first), Messenger with text.
const ask = useAsk()
const { data: site } = useSite()
const links = useContactLinks(site)
const copied = ref<number | null>(null)
async function zalo(s: Service) {
  const text = t('pricing.zaloMessage', { topic: localized(s.name) })
  try { await navigator.clipboard.writeText(text); copied.value = s.id; setTimeout(() => { copied.value = null }, 4000) }
  catch { /* clipboard blocked: Zalo still opens */ }
  window.open(links.value?.zalo, '_blank', 'noopener')
}
const messenger = (s: Service) => {
  const url = links.value?.messenger
  return url ? `${url}${url.includes('?') ? '&' : '?'}text=${encodeURIComponent(t('pricing.zaloMessage', { topic: localized(s.name) }))}` : null
}
</script>

<template>
  <div v-if="compact" class="columns">
    <div v-for="s in visible" :key="s.id" class="board">
      <h3 class="group__title"><Icon :name="s.icon" /> {{ localized(s.name) }}</h3>
      <div class="leader">
        <span>{{ t('pricing.plans', { n: s.plans.length }) }}</span>
        <span class="leader__fill" aria-hidden="true" />
        <span>{{ fromPrice(s) }}</span>
      </div>
    </div>
  </div>

  <div v-else class="services">
    <section v-for="s in visible" :id="`dv-${s.id}`" :key="s.id" class="service">
      <header class="service__head">
        <Icon :name="s.icon" class="service__icon" />
        <div>
          <h2 class="service__name">{{ localized(s.name) }}</h2>
          <p class="muted">{{ localized(s.description) }}</p>
        </div>
      </header>

      <dl v-if="s.audience || s.includes.length || s.firstSession" class="facts">
        <div v-if="s.audience">
          <dt><Icon name="ph:user-focus-duotone" /> {{ t('pricing.audience') }}</dt>
          <dd>{{ localized(s.audience) }}</dd>
        </div>
        <div v-if="s.includes.length">
          <dt><Icon name="ph:list-checks-duotone" /> {{ t('pricing.includes') }}</dt>
          <dd><ul class="ticks"><li v-for="(x, i) in s.includes" :key="i">{{ localized(x) }}</li></ul></dd>
        </div>
        <div v-if="s.firstSession">
          <dt><Icon name="ph:door-open-duotone" /> {{ t('pricing.firstSession') }}</dt>
          <dd>{{ localized(s.firstSession) }}</dd>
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
          <tr v-for="p in s.plans" :key="p.id" :class="{ 'is-highlight': p.isHighlighted }">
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
              {{ p.perSessionVnd ? fmt.price(p.perSessionVnd) : '—' }}
              <span v-if="savings(s, p)" class="save">{{ t('pricing.save', { n: savings(s, p) }) }}</span>
            </td>
          </tr>
        </tbody>
      </table>

      <div class="asks">
        <button type="button" class="btn" @click="ask.open(localized(s.name))"><Icon name="ph:chat-circle-text-duotone" /> {{ t('pricing.ask') }}</button>
        <button v-if="links" type="button" class="btn-plain asks__alt" @click="zalo(s)"><Icon name="simple-icons:zalo" size="1.4em" /> {{ t('pricing.askZalo') }}</button>
        <a v-if="messenger(s)" :href="messenger(s)!" target="_blank" rel="noopener" class="btn-plain asks__alt"><Icon name="simple-icons:messenger" /> {{ t('pricing.askMessenger') }}</a>
        <Transition name="fade"><span v-if="copied === s.id" class="muted asks__note" role="status">{{ t('pricing.zaloCopied') }}</span></Transition>
      </div>
    </section>
  </div>
</template>

<style scoped>
.services { display: grid; gap: 3.5rem; }
.service { scroll-margin-top: 5rem; }
.facts { display: grid; gap: 1rem; margin: 0 0 1.25rem; }
@media (min-width: 768px) { .facts { grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 1.5rem; } }
.facts dt { display: flex; align-items: center; gap: 0.35rem; font-size: 0.75rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--accent); font-weight: 600; margin-bottom: 0.25rem; }
.facts dd { margin: 0; font-size: 0.95rem; }
.ticks { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.2rem; }
.ticks li::before { content: '✓'; color: var(--accent); margin-right: 0.45rem; font-weight: 600; }
.save { display: block; font-size: 0.75rem; font-weight: 600; color: #2d7a55; }
html.dark .save { color: #7fc8a0; }
.asks { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; margin-top: 1rem; }
.asks__alt { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.88rem; padding: 0.55rem 0.85rem; text-decoration: none; }
.asks__note { font-size: 0.85rem; }
.fade-enter-active, .fade-leave-active { transition: opacity 0.2s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }
.service__head { display: flex; gap: 1rem; align-items: flex-start; margin-bottom: 1rem; }
.service__icon { font-size: 2rem; color: var(--accent); flex-shrink: 0; margin-top: 0.15rem; }
.service__name { font-size: clamp(1.3rem, 3vw, 1.7rem); margin-bottom: 0.2rem; }

.plans {
  width: 100%; border-collapse: collapse; font-size: 0.95rem;
  background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent);
  border-radius: 2px 2px 6px 6px; box-shadow: var(--shadow); overflow: hidden;
}
.plans th, .plans td { padding: 0.8rem 1rem; text-align: left; border-bottom: 1px solid var(--line); vertical-align: top; }
.plans thead th { font-size: 0.75rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); font-weight: 600; background: var(--bg-alt); }
.plans tbody tr:last-child > * { border-bottom: 0; }
.plans tbody th { font-weight: 600; }
.plans .num { text-align: right; white-space: nowrap; font-variant-numeric: tabular-nums; }
.is-highlight { background: color-mix(in srgb, var(--accent) 7%, transparent); }
.is-highlight > th { box-shadow: 3px 0 0 var(--accent) inset; }
.tag { display: inline-flex; align-items: center; gap: 0.25rem; margin-left: 0.5rem; font-size: 0.75rem; font-weight: 500; color: var(--accent); }
.plan__note { display: block; font-weight: 400; font-size: 0.85rem; margin-top: 0.2rem; }
.price s { display: block; font-size: 0.85rem; }
.promo { display: block; font-size: 0.75rem; color: var(--accent); }

/* Phones: each plan becomes a small labelled block instead of a cramped row. */
@media (max-width: 639px) {
  .plans thead { display: none; }
  .plans, .plans tbody, .plans tr, .plans th, .plans td { display: block; }
  .plans tr { padding: 0.6rem 0; border-bottom: 1px solid var(--line); }
  .plans tr:last-child { border-bottom: 0; }
  .plans th, .plans td { border: 0; padding: 0.25rem 1rem; }
  .plans tbody th { font-size: 1.05rem; padding-top: 0.5rem; }
  .plans td { display: flex; justify-content: space-between; gap: 1rem; text-align: right; }
  .plans td::before { content: attr(data-label); color: var(--muted); font-size: 0.85rem; text-align: left; }
  .price s, .promo, .save { display: inline; margin-left: 0.4rem; }
}
</style>
