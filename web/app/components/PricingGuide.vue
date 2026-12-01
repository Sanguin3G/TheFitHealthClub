<script setup lang="ts">
import type { Goal, Service } from '~/types/site'

// Pricing as a property sheet: pick a goal (optional), then one tab per service plus a "Compare" tab.
// Only one panel shows at a time, so the page stays short. Tab and goal live in the URL (?dich-vu=2&muc-tieu=3).
// Tab order = service order in the admin; the first service opens by default.
const props = defineProps<{ services: Service[], goals: Goal[] }>()
const { t, locale } = useI18n()
const localized = useLocalized()
const route = useRoute()
const router = useRouter()

const COMPARE = 'so-sanh'
const goal = computed(() => props.goals.find(g => g.id === Number(route.query['muc-tieu'])) ?? null)
const fits = (s: Service) => goal.value?.serviceIds.includes(s.id) ?? false
const tab = computed(() => {
  const q = String(route.query['dich-vu'] ?? '')
  if (q === COMPARE) return COMPARE
  const chosen = props.services.find(s => String(s.id) === q)?.id
  if (chosen) return chosen
  const forVisitors = locale.value !== 'vi' ? props.services.find(s => s.forForeignVisitors)?.id : undefined
  return forVisitors ?? props.services[0]?.id ?? COMPARE
})
const current = computed(() => props.services.find(s => s.id === tab.value) ?? null)

const go = (query: Record<string, string | number | undefined>) => router.replace({ query: { ...route.query, ...query } })
const openTab = (id: number | string) => go({ 'dich-vu': id })
// Picking a goal opens its best-fit service; picking it again clears it.
function pickGoal(g: Goal) {
  if (goal.value?.id === g.id) return go({ 'muc-tieu': undefined })
  go({ 'muc-tieu': g.id, 'dich-vu': g.serviceIds[0] })
}

// Arrow keys move between tabs, like a desktop dialog.
const ids = computed<(number | string)[]>(() => [...props.services.map(s => s.id), COMPARE])
const tabEls = ref<HTMLButtonElement[]>([])
const strip = ref<{ reveal: (el?: HTMLElement | null) => void }>()
// Whatever opens a tab (a goal, a link, the keyboard), slide the strip so that tab is on screen.
watch(tab, () => nextTick(() => strip.value?.reveal(tabEls.value[ids.value.indexOf(tab.value)])))
onMounted(() => strip.value?.reveal(tabEls.value[ids.value.indexOf(tab.value)]))
function onKey(e: KeyboardEvent) {
  const step = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0
  if (!step) return
  e.preventDefault()
  const i = (ids.value.indexOf(tab.value) + step + ids.value.length) % ids.value.length
  openTab(ids.value[i]!)
  nextTick(() => tabEls.value[i]?.focus())
}
</script>

<template>
  <div class="guide">
    <div v-if="goals.length" class="goals">
      <h2 class="goals__title">{{ t('pricing.goalTitle') }}</h2>
      <div class="goals__list" role="group" :aria-label="t('pricing.goalTitle')">
        <button v-for="g in goals" :key="g.id" type="button" class="goal" :aria-pressed="goal?.id === g.id" @click="pickGoal(g)">
          <Icon :name="g.icon" /> {{ localized(g.name) }}
        </button>
      </div>
      <Transition name="fade" mode="out-in">
        <p v-if="goal?.advice" :key="goal.id" class="goals__advice"><Icon name="ph:lightbulb-duotone" /> {{ localized(goal.advice) }}</p>
        <p v-else-if="!goal" class="goals__advice muted">{{ t('pricing.goalHint') }}</p>
      </Transition>
    </div>

    <div class="sheet">
      <HScroll ref="strip" class="tabs-wrap" inner="tabs" role="tablist" :label="t('nav.pricing')" @keydown="onKey">
        <button
          v-for="(s, i) in services" :id="`tab-${s.id}`" :key="s.id" :ref="el => { if (el) tabEls[i] = el as HTMLButtonElement }"
          type="button" role="tab" class="tab" :class="{ 'tab--fit': fits(s) }"
          :aria-selected="tab === s.id" :tabindex="tab === s.id ? 0 : -1" aria-controls="tab-panel" @click="openTab(s.id)"
        >
          <Icon :name="s.icon" /> {{ localized(s.name) }}
          <span v-if="fits(s)" class="tab__dot" :title="t('pricing.fits')" />
        </button>
        <button
          :ref="el => { if (el) tabEls[services.length] = el as HTMLButtonElement }"
          type="button" role="tab" class="tab tab--compare" :aria-selected="tab === COMPARE" :tabindex="tab === COMPARE ? 0 : -1"
          aria-controls="tab-panel" @click="openTab(COMPARE)"
        >
          <Icon name="ph:columns-duotone" /> {{ t('pricing.compareTitle') }}
        </button>
      </HScroll>

      <div id="tab-panel" class="sheet__body" role="tabpanel" :aria-labelledby="current ? `tab-${current.id}` : undefined">
        <Transition name="swap" mode="out-in">
          <ServicePanel v-if="current" :key="current.id" :service="current" />
          <ServiceCompare v-else key="compare" :services="services" :goal="goal" @open="openTab" />
        </Transition>
      </div>
    </div>
  </div>
</template>

<style scoped>
.guide { display: grid; gap: 1.75rem; }
.guide > * { min-width: 0; } /* lets the tab strip scroll instead of widening the page on phones */
.goals__title { font-size: 1.15rem; margin-bottom: 0.75rem; }
.goals__list { display: flex; flex-wrap: wrap; gap: 0.5rem; }
.goal {
  display: inline-flex; align-items: center; gap: 0.4rem; font: inherit; font-size: 0.92rem; cursor: pointer;
  padding: 0.45rem 0.9rem; border-radius: 999px; color: var(--text);
  background: var(--surface); border: 1px solid var(--line);
  transition: background 0.15s ease, border-color 0.15s ease, color 0.15s ease;
}
.goal:hover { border-color: var(--accent); }
.goal[aria-pressed='true'] { background: var(--brand); border-color: var(--brand); color: var(--on-brand); }
.goal[aria-pressed='true'] .iconify [opacity] { fill: var(--on-brand); }
.goals__advice { margin-top: 0.75rem; display: flex; gap: 0.45rem; align-items: baseline; max-width: 60ch; }
.goals__advice .iconify { color: var(--accent); }

/* Property sheet: the selected tab joins the panel below it; the others sit slightly back. */
.tabs-wrap { z-index: 1; margin-bottom: -1px; }
.tabs-wrap :deep(.tabs) { display: flex; gap: 0.25rem; padding: 0 0.5rem; }
.tab {
  flex-shrink: 0; position: relative; display: inline-flex; align-items: center; gap: 0.45rem;
  font: inherit; font-size: 0.92rem; color: var(--muted); cursor: pointer; white-space: nowrap;
  padding: 0.6rem 1rem 0.55rem; margin-top: 0.3rem;
  background: var(--bg-alt); border: 1px solid var(--line); border-bottom-color: var(--line); border-radius: 8px 8px 0 0;
  transition: color 0.15s ease, background 0.15s ease, margin 0.15s ease, padding 0.15s ease;
}
.tab:hover { color: var(--text); }
.tab[aria-selected='true'] {
  color: var(--text); font-weight: 600; margin-top: 0; padding-bottom: 0.85rem;
  background: var(--surface); border-bottom-color: var(--surface); border-top: 3px solid var(--accent);
}
.tab--compare { margin-left: auto; }
.tab__dot { width: 0.45rem; height: 0.45rem; border-radius: 50%; background: var(--accent); box-shadow: 0 0 0 3px var(--glow); }
.sheet__body {
  background: var(--surface); border: 1px solid var(--line); border-radius: 0 0 var(--radius) var(--radius);
  box-shadow: var(--shadow); padding: clamp(1rem, 3vw, 1.75rem);
}
.swap-enter-active, .swap-leave-active { transition: opacity 0.16s ease, transform 0.16s ease; }
.swap-enter-from { opacity: 0; transform: translateY(6px); }
.swap-leave-to { opacity: 0; }
.fade-enter-active, .fade-leave-active { transition: opacity 0.15s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }
@media (max-width: 639px) { .tab--compare { margin-left: 0; } }
</style>
