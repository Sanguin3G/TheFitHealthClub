<script setup lang="ts">
import type { Occurrence, Site } from '~/types/site'

// Week calendar. The week lives in the URL (?tuan=2026-12-07) so it can be shared and survives reloads.
const props = defineProps<{ site: Site }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()
const route = useRoute()
const router = useRouter()

const today = vnToday()
const thisWeek = mondayOf(today)
const week = computed(() => {
  const q = typeof route.query.tuan === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(route.query.tuan) ? route.query.tuan : thisWeek
  return mondayOf(q)
})
const goTo = (monday: string) => router.replace({ query: { ...route.query, tuan: monday === thisWeek ? undefined : monday } })

const { data, status } = await useSchedule(week)

const classType = ref<number | ''>('')
const coach = ref<number | ''>('')

const typeName = (id: number) => localized(props.site.classTypes.find(c => c.id === id)?.name)
const coachName = (id: number | null) => props.site.coaches.find(c => c.id === id)?.name ?? ''

const days = computed(() => Array.from({ length: 7 }, (_, i) => {
  const date = addDays(week.value, i)
  const closure = data.value?.closures.find(c => c.date === date) ?? null
  const classes = (data.value?.classes ?? [])
    .filter(c => c.date === date)
    .filter(c => classType.value === '' || c.classTypeId === classType.value)
    .filter(c => coach.value === '' || c.coachId === coach.value)
  return { date, day: dayOf(date), isToday: date === today, isPast: date < today, closure, classes }
}))

const range = computed(() => `${fmt.date(week.value)} – ${fmt.date(addDays(week.value, 6), true)}`)
const hasClasses = computed(() => days.value.some(d => d.classes.length))
const spots = (c: Occurrence) => t('schedule.capacity', { n: c.capacity })
</script>

<template>
  <div class="week">
    <div class="week__bar">
      <nav class="week__nav" :aria-label="t('schedule.weekNav')">
        <button type="button" class="week__step" :aria-label="t('schedule.prev')" @click="goTo(addDays(week, -7))">
          <Icon name="ph:caret-left" />
        </button>
        <strong class="week__range" aria-live="polite">{{ range }}</strong>
        <button type="button" class="week__step" :aria-label="t('schedule.next')" @click="goTo(addDays(week, 7))">
          <Icon name="ph:caret-right" />
        </button>
        <button v-if="week !== thisWeek" type="button" class="week__today" @click="goTo(thisWeek)">{{ t('schedule.thisWeek') }}</button>
      </nav>

      <div class="week__filters">
        <label>
          <span class="muted">{{ t('schedule.class') }}</span>
          <select v-model="classType">
            <option value="">{{ t('schedule.all') }}</option>
            <option v-for="c in site.classTypes" :key="c.id" :value="c.id">{{ localized(c.name) }}</option>
          </select>
        </label>
        <label>
          <span class="muted">{{ t('schedule.coach') }}</span>
          <select v-model="coach">
            <option value="">{{ t('schedule.all') }}</option>
            <option v-for="c in site.coaches" :key="c.id" :value="c.id">{{ c.name }}</option>
          </select>
        </label>
      </div>
    </div>

    <div class="week__grid" :class="{ 'is-loading': status === 'pending' }">
      <section
        v-for="d in days"
        :key="d.date"
        class="day"
        :class="{ 'day--today': d.isToday, 'day--past': d.isPast, 'day--closed': d.closure, 'day--empty': !d.classes.length && !d.closure }"
      >
        <header class="day__head">
          <span class="day__name">{{ fmt.day(d.day) }}</span>
          <span class="day__date">{{ fmt.date(d.date) }}</span>
          <span v-if="d.isToday" class="day__badge">{{ t('schedule.today') }}</span>
        </header>

        <p v-if="d.closure" class="day__closed">
          <Icon name="ph:door-duotone" /> {{ t('schedule.closed') }}<template v-if="d.closure.note">: {{ localized(d.closure.note) }}</template>
        </p>

        <article
          v-for="c in d.classes"
          :key="`${c.slotId}-${c.date}`"
          class="cls"
          :class="{ 'cls--cancelled': c.status === 'Cancelled', 'cls--changed': c.status === 'Changed' }"
        >
          <p class="cls__time">{{ fmt.hhmm(c.start) }}–{{ fmt.hhmm(c.end) }}</p>
          <p class="cls__name">{{ typeName(c.classTypeId) }}</p>
          <p class="cls__meta muted">
            <span v-if="c.coachId"><Icon name="ph:user-circle-duotone" /> {{ coachName(c.coachId) }}</span>
            <span><Icon name="ph:users-three-duotone" /> {{ spots(c) }}</span>
          </p>
          <p v-if="c.status !== 'Scheduled'" class="cls__status">
            {{ c.status === 'Cancelled' ? t('schedule.cancelled') : t('schedule.changed') }}<template v-if="c.note">: {{ localized(c.note) }}</template>
          </p>
        </article>

        <p v-if="!d.classes.length && !d.closure" class="day__none muted">{{ t('schedule.noClasses') }}</p>
      </section>
    </div>

    <p v-if="!hasClasses && status !== 'pending'" class="muted week__empty">{{ t('schedule.emptyWeek') }}</p>
  </div>
</template>

<style scoped>
.week__bar { display: flex; flex-wrap: wrap; align-items: end; justify-content: space-between; gap: 1rem 2rem; margin-bottom: 1.25rem; }
.week__nav { display: flex; align-items: center; gap: 0.5rem; }
.week__range { font-size: 1.05rem; min-width: 12ch; text-align: center; font-variant-numeric: tabular-nums; }
.week__step {
  display: grid; place-items: center; width: 2.25rem; height: 2.25rem; font-size: 1rem; cursor: pointer;
  color: var(--text); background: var(--surface); border: 1px solid var(--line); border-radius: 6px;
}
.week__step:hover { background: var(--bg-alt); }
.week__today { font: inherit; font-size: 0.85rem; color: var(--text); background: none; border: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--accent); text-underline-offset: 0.25em; }

.week__filters { display: flex; flex-wrap: wrap; gap: 0.75rem 1.25rem; }
.week__filters label { display: grid; gap: 0.25rem; font-size: 0.8rem; }
.week__filters select {
  font: inherit; font-size: 0.9rem; color: var(--text); background: var(--surface);
  border: 1px solid var(--line); border-radius: 6px; padding: 0.4rem 2rem 0.4rem 0.6rem; min-width: 11rem;
}

.week__grid { display: grid; gap: 0.75rem; transition: opacity 0.2s ease; }
.week__grid.is-loading { opacity: 0.5; }

.day { background: var(--surface); border: 1px solid var(--line); border-radius: 6px; padding: 0.75rem; display: grid; gap: 0.5rem; align-content: start; }
.day--today { border-color: var(--accent); box-shadow: 0 0 0 1px var(--accent), 0 0 18px -6px var(--glow); }
.day--past { opacity: 0.6; }
.day--closed { background: repeating-linear-gradient(135deg, var(--bg-alt) 0 8px, transparent 8px 16px), var(--surface); }
.day__head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0 0.5rem; padding-bottom: 0.4rem; border-bottom: 1px solid var(--line); }
.day__name { font-weight: 600; white-space: nowrap; }
.day__date { color: var(--muted); font-size: 0.85rem; font-variant-numeric: tabular-nums; }
.day__badge { flex-basis: 100%; font-size: 0.7rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--accent); }
.day__closed { display: flex; align-items: center; gap: 0.35rem; font-size: 0.9rem; color: var(--accent); }
.day__none { font-size: 0.85rem; }

.cls { border-left: 3px solid var(--accent); padding: 0.35rem 0 0.35rem 0.6rem; display: grid; gap: 0.1rem; }
.cls__time { font-size: 0.8rem; font-variant-numeric: tabular-nums; color: var(--muted); }
.cls__name { font-weight: 600; line-height: 1.3; }
.cls__meta { display: flex; flex-wrap: wrap; gap: 0.15rem 0.75rem; font-size: 0.8rem; }
.cls__meta span { display: inline-flex; align-items: center; gap: 0.25rem; }
.cls__status { font-size: 0.8rem; color: var(--accent); font-weight: 500; }
.cls--cancelled { border-left-color: var(--line); }
.cls--cancelled .cls__name, .cls--cancelled .cls__time { text-decoration: line-through; color: var(--muted); }
.week__empty { margin-top: 1rem; }

/* Phones: show only days that have something; desktop: a real 7-column week. */
@media (max-width: 899px) {
  .day--empty { display: none; }
}
@media (min-width: 900px) {
  .week__grid { grid-template-columns: repeat(7, minmax(0, 1fr)); gap: 0.5rem; }
  .day { min-height: 10rem; padding: 0.6rem; }
  .day__none { display: none; }
}
</style>
