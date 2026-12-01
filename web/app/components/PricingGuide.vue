<script setup lang="ts">
import type { Goal, Service } from '~/types/site'

// Top of the pricing page: pick a goal → the fitting services light up in a short comparison.
// The chosen goal lives in the URL (?muc-tieu=2) so it can be shared.
const props = defineProps<{ services: Service[], goals: Goal[] }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()
const route = useRoute()
const router = useRouter()

const goalId = computed(() => Number(route.query['muc-tieu']) || null)
const goal = computed(() => props.goals.find(g => g.id === goalId.value) ?? null)
const pick = (id: number | null) => router.replace({ query: { ...route.query, 'muc-tieu': id ?? undefined } })
const fits = (s: Service) => goal.value?.serviceIds.includes(s.id) ?? false

// Suggested services first, in the goal's order; the rest keep their usual order.
const rows = computed(() => {
  const g = goal.value
  if (!g) return props.services
  const rank = (s: Service) => { const i = g.serviceIds.indexOf(s.id); return i < 0 ? 99 : i }
  return [...props.services].sort((a, b) => rank(a) - rank(b))
})
const fromPrice = (s: Service) => {
  const prices = s.plans.map(p => p.priceVnd).filter((v): v is number => v != null)
  return prices.length ? fmt.price(Math.min(...prices)) : t('prices.contact')
}
</script>

<template>
  <div class="guide">
    <div v-if="goals.length" class="goals">
      <h2 class="goals__title">{{ t('pricing.goalTitle') }}</h2>
      <div class="goals__list" role="radiogroup" :aria-label="t('pricing.goalTitle')">
        <button
          v-for="g in goals" :key="g.id" type="button" role="radio" class="goal"
          :aria-checked="goalId === g.id" @click="pick(goalId === g.id ? null : g.id)"
        >
          <Icon :name="g.icon" /> {{ localized(g.name) }}
        </button>
        <button v-if="goal" type="button" class="goal goal--reset" @click="pick(null)">{{ t('pricing.anyGoal') }}</button>
      </div>
      <Transition name="fade" mode="out-in">
        <p v-if="goal?.advice" :key="goal.id" class="goals__advice"><Icon name="ph:lightbulb-duotone" /> {{ localized(goal.advice) }}</p>
        <p v-else-if="!goal" class="goals__advice muted">{{ t('pricing.goalHint') }}</p>
      </Transition>
    </div>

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
      <TransitionGroup tag="tbody" name="row">
        <tr v-for="s in rows" :key="s.id" :class="{ 'is-fit': fits(s), 'is-dim': goal && !fits(s) }">
          <th scope="row">
            <a :href="`#dv-${s.id}`" class="compare__name"><Icon :name="s.icon" /> {{ localized(s.name) }}</a>
            <span v-if="fits(s)" class="fit"><Icon name="ph:check-circle-duotone" /> {{ t('pricing.fits') }}</span>
          </th>
          <td :data-label="t('pricing.format')">{{ s.format ? localized(s.format) : '—' }}</td>
          <td :data-label="t('pricing.coach')" class="c">
            <Icon v-if="s.withCoach" name="ph:check-bold" class="yes" :aria-label="t('pricing.yes')" />
            <span v-else class="muted">—</span>
          </td>
          <td :data-label="t('pricing.intensity')">
            <span v-if="s.intensity" class="meter" :title="t(`pricing.levels.${s.intensity - 1}`)">
              <i v-for="n in 3" :key="n" :class="{ on: n <= s.intensity }" />
              <span class="meter__label">{{ t(`pricing.levels.${s.intensity - 1}`) }}</span>
            </span>
            <span v-else class="muted">—</span>
          </td>
          <td :data-label="t('pricing.startsAt')" class="num"><strong>{{ fromPrice(s) }}</strong></td>
        </tr>
      </TransitionGroup>
    </table>
  </div>
</template>

<style scoped>
.guide { display: grid; gap: 1.5rem; }
.goals__title { font-size: 1.15rem; margin-bottom: 0.75rem; }
.goals__list { display: flex; flex-wrap: wrap; gap: 0.5rem; }
.goal {
  display: inline-flex; align-items: center; gap: 0.4rem; font: inherit; font-size: 0.92rem; cursor: pointer;
  padding: 0.5rem 0.9rem; border-radius: 999px; color: var(--text);
  background: var(--surface); border: 1px solid var(--line); box-shadow: 0 1px 0 rgb(255 255 255 / 0.4) inset;
  transition: background 0.15s ease, border-color 0.15s ease, color 0.15s ease;
}
.goal:hover { border-color: var(--accent); }
.goal[aria-checked='true'] { background: var(--brand); border-color: var(--brand); color: var(--on-brand); }
.goal[aria-checked='true'] .iconify [opacity] { fill: var(--on-brand); }
.goal--reset { background: none; border-style: dashed; color: var(--muted); }
.goals__advice { margin-top: 0.75rem; display: flex; gap: 0.45rem; align-items: baseline; max-width: 60ch; }
.goals__advice .iconify { color: var(--accent); }

.compare {
  width: 100%; border-collapse: collapse; font-size: 0.93rem;
  background: var(--surface); border: 1px solid var(--line); border-radius: var(--radius); box-shadow: var(--shadow);
}
.compare th, .compare td { padding: 0.7rem 0.9rem; text-align: left; border-bottom: 1px solid var(--line); vertical-align: middle; }
.compare thead th { font-size: 0.72rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); font-weight: 600; background: var(--bg-alt); }
.compare tbody tr:last-child > * { border-bottom: 0; }
.compare .num { text-align: right; white-space: nowrap; font-variant-numeric: tabular-nums; }
.compare .c { text-align: center; }
.compare__name { display: inline-flex; align-items: center; gap: 0.4rem; font-weight: 600; text-decoration: none; }
.compare__name:hover { text-decoration: underline; }
.compare tbody tr { transition: opacity 0.25s ease, background 0.25s ease; }
.is-fit { background: color-mix(in srgb, var(--accent) 9%, transparent); }
.is-fit > th { box-shadow: 3px 0 0 var(--accent) inset; }
.is-dim { opacity: 0.5; }
.fit { display: inline-flex; align-items: center; gap: 0.2rem; margin-left: 0.5rem; font-size: 0.75rem; color: var(--accent); font-weight: 500; }
.yes { color: var(--brand-hi); font-size: 1.1rem; }
html.dark .yes { color: var(--accent); }
.meter { display: inline-flex; align-items: center; gap: 3px; }
.meter i { width: 0.9rem; height: 0.4rem; border-radius: 2px; background: var(--line); }
.meter i.on { background: var(--accent); }
.meter__label { margin-left: 0.4rem; font-size: 0.82rem; color: var(--muted); }
.row-move { transition: transform 0.35s cubic-bezier(0.2, 0.8, 0.2, 1); }
.fade-enter-active, .fade-leave-active { transition: opacity 0.15s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }

@media (max-width: 639px) {
  .compare thead { display: none; }
  .compare, .compare tbody, .compare tr, .compare th, .compare td { display: block; }
  .compare tr { padding: 0.5rem 0; border-bottom: 1px solid var(--line); }
  .compare tr:last-child { border-bottom: 0; }
  .compare th, .compare td { border: 0; padding: 0.2rem 1rem; }
  .compare td { display: flex; justify-content: space-between; align-items: center; gap: 1rem; }
  .compare td::before { content: attr(data-label); color: var(--muted); font-size: 0.85rem; }
  .compare .c { text-align: right; }
}
</style>
