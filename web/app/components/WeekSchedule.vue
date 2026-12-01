<script setup lang="ts">
import type { Occurrence, Site } from '~/types/site'

// Visitor week calendar: compact 7-column editorial board + agenda list on desktop,
// interactive 7-day strip on mobile, clear Today + live VN time + Sunday red, and click-to-reserve modal.
const props = defineProps<{ site: Site }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()
const route = useRoute()
const router = useRouter()
const ask = useAsk()
const links = useContactLinks(toRef(props, 'site'))

const today = vnToday()
const thisWeek = mondayOf(today)
const week = computed(() => {
  const q = typeof route.query.tuan === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(route.query.tuan) ? route.query.tuan : thisWeek
  return mondayOf(q)
})
const goTo = (monday: string) => router.replace({ query: { ...route.query, tuan: monday === thisWeek ? undefined : monday } })

const { data, status } = await useSchedule(week)

const viewMode = ref<'week' | 'list'>('week')
const classType = ref<number | ''>('')
const coach = ref<number | ''>('')
const pickedDay = ref<string | null>(null)
// Phone day strip: start with today in view (later in the week it would sit off-screen).
const strip = ref<{ reveal: (el?: HTMLElement | null) => void }>()
const revealToday = () => nextTick(() => strip.value?.reveal(document.querySelector<HTMLElement>('.mstrip__day.is-today')))
onMounted(revealToday)
const detail = ref<Occurrence | null>(null)

const typeOf = (id: number) => props.site.classTypes.find(c => c.id === id)
const typeName = (id: number) => localized(typeOf(id)?.name)
const typeColor = (id: number) => typeOf(id)?.color ?? 'var(--accent)'
const coachName = (id: number | null) => props.site.coaches.find(c => c.id === id)?.name ?? ''

const dayHours = (date: string, day: ReturnType<typeof dayOf>) => {
  const sp = props.site.specialHours.find(x => x.date === date)
  if (sp) return sp.isClosed ? t('visit.closed') : `${fmt.hhmm(sp.opens)}–${fmt.hhmm(sp.closes)}`
  const wk = props.site.openingHours.find(h => h.day === day)
  return wk?.opens && wk?.closes ? `${fmt.hhmm(wk.opens)}–${fmt.hhmm(wk.closes)}` : t('visit.closed')
}

const days = computed(() => Array.from({ length: 7 }, (_, i) => {
  const date = addDays(week.value, i)
  const day = dayOf(date)
  const closure = data.value?.closures.find(c => c.date === date) ?? null
  const classes = (data.value?.classes ?? [])
    .filter(c => c.date === date)
    .filter(c => classType.value === '' || c.classTypeId === classType.value)
    .filter(c => coach.value === '' || c.coachId === coach.value)
    .slice()
    .sort((a, b) => a.start.localeCompare(b.start))
  return {
    date,
    day,
    isToday: date === today,
    isSunday: day === 'Sunday',
    isPast: date < today,
    hours: dayHours(date, day),
    closure,
    classes,
  }
}))

// Mobile day selector: shows selected day if tapped, else active days cleanly.
watch(week, () => { pickedDay.value = null; revealToday() })
const mobileDays = computed(() => (pickedDay.value ? days.value.filter(d => d.date === pickedDay.value) : days.value))
// Every day of the week, so a day with no group class reads as "none" instead of looking missing.
const agendaDays = computed(() => days.value)

// Live Vietnam clock string shown on Today's column header.
const nowTime = ref<string | null>(null)
function updateNow() {
  nowTime.value = new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Asia/Ho_Chi_Minh', hour: '2-digit', minute: '2-digit', hour12: false,
  }).format(new Date())
}
onMounted(() => { updateNow(); const id = setInterval(updateNow, 60_000); onUnmounted(() => clearInterval(id)) })

const range = computed(() => `${fmt.date(week.value)} – ${fmt.date(addDays(week.value, 6), true)}`)
const hasClasses = computed(() => days.value.some(d => d.classes.length))
const spots = (c: Occurrence) => t('schedule.capacity', { n: c.capacity })
const toggleType = (id: number) => { classType.value = classType.value === id ? '' : id }

function reserveFromDetail(c: Occurrence) {
  const label = `${typeName(c.classTypeId)} · ${fmt.day(dayOf(c.date))} ${fmt.date(c.date)} ${fmt.hhmm(c.start)}`
  detail.value = null
  ask.open(label)
}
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

      <div class="week__tools">
        <div class="week__view" role="group" aria-label="View mode">
          <button type="button" :aria-pressed="viewMode === 'week'" @click="viewMode = 'week'">
            <Icon name="ph:calendar-blank-duotone" /> {{ t('schedule.viewWeek') }}
          </button>
          <button type="button" :aria-pressed="viewMode === 'list'" @click="viewMode = 'list'">
            <Icon name="ph:list-bullets-duotone" /> {{ t('schedule.viewList') }}
          </button>
        </div>

        <label class="week__coach">
          <span class="sr-only">{{ t('schedule.coach') }}</span>
          <select v-model="coach" :aria-label="t('schedule.coach')">
            <option value="">{{ t('schedule.coach') }}: {{ t('schedule.all') }}</option>
            <option v-for="c in site.coaches" :key="c.id" :value="c.id">{{ c.name }}</option>
          </select>
        </label>
      </div>
    </div>

    <!-- Interactive class-type colour legend -->
    <div v-if="site.classTypes.length" class="legend">
      <span class="muted legend__hint">{{ t('schedule.legendHint') }}</span>
      <button
        v-for="ct in site.classTypes"
        :key="ct.id"
        type="button"
        class="legend__btn"
        :class="{ 'is-on': classType === ct.id, 'is-dim': classType !== '' && classType !== ct.id }"
        @click="toggleType(ct.id)"
      >
        <i :style="{ background: ct.color }" />
        {{ localized(ct.name) }}
      </button>
      <button v-if="classType !== ''" type="button" class="week__today" @click="classType = ''">{{ t('schedule.all') }}</button>
    </div>

    <!-- Desktop Compact Weekly Editorial Board (no tall empty hour desert) -->
    <div v-if="viewMode === 'week'" class="wboard" :class="{ 'is-loading': status === 'pending' }">
      <section
        v-for="d in days"
        :key="`w-${d.date}`"
        class="wcol"
        :class="{ 'is-today': d.isToday, 'is-sun': d.isSunday, 'is-past': d.isPast, 'is-closed': d.closure }"
      >
        <header class="wcol__head">
          <div class="wcol__top">
            <span class="wcol__day">{{ fmt.day(d.day) }}</span>
            <span v-if="d.isToday" class="wcol__badge">{{ t('schedule.today') }}</span>
          </div>
          <div class="wcol__sub">
            <span class="wcol__date">{{ fmt.date(d.date) }}</span>
            <span v-if="d.isToday && nowTime" class="wcol__now">{{ nowTime }}</span>
          </div>
          <span class="wcol__hours">{{ d.hours }}</span>
        </header>

        <div class="wcol__body">
          <p v-if="d.closure" class="wcol__closed">
            <Icon name="ph:door-duotone" /> {{ t('schedule.closed') }}<template v-if="d.closure.note">: {{ localized(d.closure.note) }}</template>
          </p>

          <button
            v-for="c in d.classes"
            :key="`${c.slotId}-${c.date}`"
            type="button"
            class="wslot"
            :class="{ 'wslot--cancelled': c.status === 'Cancelled', 'wslot--changed': c.status === 'Changed' }"
            :style="{ '--cls-color': typeColor(c.classTypeId) }"
            @click="detail = c"
          >
            <span class="wslot__time">{{ fmt.hhmm(c.start) }}–{{ fmt.hhmm(c.end) }}</span>
            <strong class="wslot__name">{{ typeName(c.classTypeId) }}</strong>
            <span v-if="c.coachId" class="wslot__meta"><Icon name="ph:user-circle-duotone" /> {{ coachName(c.coachId) }}</span>
            <span class="wslot__meta"><Icon name="ph:users-three-duotone" /> {{ spots(c) }}</span>
            <span v-if="c.status !== 'Scheduled'" class="wslot__flag">
              {{ c.status === 'Cancelled' ? t('schedule.cancelled') : t('schedule.changed') }}
            </span>
          </button>

          <p v-if="!d.classes.length && !d.closure" class="wcol__rest">
            {{ d.isSunday && d.hours === t('visit.closed') ? t('visit.closed') : t('schedule.ptByAppt') }}
          </p>
        </div>
      </section>
    </div>

    <!-- Desktop Agenda List View -->
    <div v-if="viewMode === 'list'" class="agenda board" :class="{ 'is-loading': status === 'pending' }">
      <div
        v-for="d in agendaDays"
        :key="`a-${d.date}`"
        class="agenda__row"
        :class="{ 'is-today': d.isToday, 'is-sun': d.isSunday, 'is-past': d.isPast, 'is-quiet': !d.classes.length && !d.closure }"
      >
        <div class="agenda__day">
          <div class="wcol__top">
            <strong class="agenda__name">{{ fmt.day(d.day) }}</strong>
            <span v-if="d.isToday" class="wcol__badge">{{ t('schedule.today') }}</span>
          </div>
          <span class="muted agenda__date">{{ fmt.date(d.date, true) }}</span>
          <span class="muted agenda__hours">{{ d.hours }}</span>
        </div>

        <div class="agenda__items">
          <p v-if="d.closure" class="day__closed">
            <Icon name="ph:door-duotone" /> {{ t('schedule.closed') }}<template v-if="d.closure.note">: {{ localized(d.closure.note) }}</template>
          </p>

          <button
            v-for="c in d.classes"
            :key="`${c.slotId}-${c.date}`"
            type="button"
            class="cls cls--row"
            :class="{ 'cls--cancelled': c.status === 'Cancelled', 'cls--changed': c.status === 'Changed' }"
            :style="{ '--cls-color': typeColor(c.classTypeId) }"
            @click="detail = c"
          >
            <span class="cls__time">{{ fmt.hhmm(c.start) }}–{{ fmt.hhmm(c.end) }}</span>
            <span class="cls__name">{{ typeName(c.classTypeId) }}</span>
            <span class="cls__meta muted">
              <span v-if="c.coachId"><Icon name="ph:user-circle-duotone" /> {{ coachName(c.coachId) }}</span>
              <span><Icon name="ph:users-three-duotone" /> {{ spots(c) }}</span>
            </span>
            <span v-if="c.status !== 'Scheduled'" class="cls__status">
              {{ c.status === 'Cancelled' ? t('schedule.cancelled') : t('schedule.changed') }}<template v-if="c.note">: {{ localized(c.note) }}</template>
            </span>
          </button>

          <p v-if="!d.classes.length && !d.closure" class="muted agenda__none">
            {{ d.isSunday && d.hours === t('visit.closed') ? t('schedule.sundayClosed') : t('schedule.noGroupClass') }}
          </p>
        </div>
      </div>
    </div>

    <!-- Mobile 7-day selector strip -->
    <HScroll ref="strip" class="mstrip-wrap" inner="mstrip" bar>
      <button type="button" class="mstrip__all" :class="{ 'is-on': pickedDay === null }" @click="pickedDay = null">
        {{ t('schedule.allClasses') }}
      </button>
      <button
        v-for="d in days"
        :key="`m-${d.date}`"
        type="button"
        class="mstrip__day"
        :class="{ 'is-on': pickedDay === d.date, 'is-today': d.isToday, 'is-sun': d.isSunday }"
        @click="pickedDay = pickedDay === d.date ? null : d.date"
      >
        <span class="mstrip__w">{{ fmt.day(d.day) }}</span>
        <strong class="mstrip__d">{{ fmt.date(d.date) }}</strong>
        <span class="mstrip__dots">
          <i v-for="c in d.classes.slice(0, 4)" :key="`${c.slotId}-${c.date}`" :style="{ background: typeColor(c.classTypeId) }" />
        </span>
      </button>
    </HScroll>

    <!-- Mobile Day List -->
    <div class="week__grid" :class="{ 'is-loading': status === 'pending' }">
      <section
        v-for="d in mobileDays"
        :key="d.date"
        class="day"
        :class="{ 'day--today': d.isToday, 'day--sun': d.isSunday, 'day--past': d.isPast, 'day--closed': d.closure, 'day--empty': !d.classes.length && !d.closure && !d.isToday && !d.isSunday && pickedDay === null }"
      >
        <header class="day__head">
          <span class="day__name">{{ fmt.day(d.day) }}</span>
          <span class="day__date">{{ fmt.date(d.date) }}</span>
          <span v-if="d.isToday" class="day__badge">{{ t('schedule.today') }}</span>
          <span class="day__hours muted">{{ d.hours }}</span>
        </header>

        <p v-if="d.closure" class="day__closed">
          <Icon name="ph:door-duotone" /> {{ t('schedule.closed') }}<template v-if="d.closure.note">: {{ localized(d.closure.note) }}</template>
        </p>

        <button
          v-for="c in d.classes"
          :key="`${c.slotId}-${c.date}`"
          type="button"
          class="cls"
          :class="{ 'cls--cancelled': c.status === 'Cancelled', 'cls--changed': c.status === 'Changed' }"
          :style="{ '--cls-color': typeColor(c.classTypeId) }"
          @click="detail = c"
        >
          <span class="cls__time">{{ fmt.hhmm(c.start) }}–{{ fmt.hhmm(c.end) }}</span>
          <span class="cls__name">{{ typeName(c.classTypeId) }}</span>
          <span class="cls__meta muted">
            <span v-if="c.coachId"><Icon name="ph:user-circle-duotone" /> {{ coachName(c.coachId) }}</span>
            <span><Icon name="ph:users-three-duotone" /> {{ spots(c) }}</span>
          </span>
          <span v-if="c.status !== 'Scheduled'" class="cls__status">
            {{ c.status === 'Cancelled' ? t('schedule.cancelled') : t('schedule.changed') }}<template v-if="c.note">: {{ localized(c.note) }}</template>
          </span>
        </button>

        <p v-if="!d.classes.length && !d.closure" class="day__none muted">
          {{ d.isSunday && d.hours === t('visit.closed') ? t('schedule.sundayClosed') : t('schedule.noGroupClass') }}
        </p>
      </section>
    </div>

    <p v-if="!hasClasses && status !== 'pending'" class="muted week__empty">{{ t('schedule.emptyWeek') }}</p>

    <aside class="week__foot">
      <p class="muted"><Icon name="ph:calendar-check-duotone" /> {{ t('schedule.privateNote') }}</p>
      <button type="button" class="week__cta" @click="ask.open(t('ask.freeTrialTopic'))">
        {{ t('schedule.bookTrial') }} <Icon name="ph:arrow-right" />
      </button>
    </aside>

    <!-- Class detail modal -->
    <SiteDialog :open="!!detail" :title="detail ? typeName(detail.classTypeId) : t('schedule.classDetail')" @close="detail = null">
      <div v-if="detail" class="cdet">
        <p class="cdet__head">
          <i class="cdet__dot" :style="{ background: typeColor(detail.classTypeId) }" />
          <strong>{{ fmt.day(dayOf(detail.date)) }} {{ fmt.date(detail.date, true) }}</strong>
          <span>· {{ fmt.hhmm(detail.start) }}–{{ fmt.hhmm(detail.end) }}</span>
        </p>
        <p v-if="typeOf(detail.classTypeId)?.description" class="muted">{{ localized(typeOf(detail.classTypeId)!.description) }}</p>

        <div class="board cdet__meta">
          <div v-if="detail.coachId" class="leader">
            <span class="muted">{{ t('schedule.coach') }}</span>
            <span class="leader__fill" aria-hidden="true" />
            <span>{{ coachName(detail.coachId) }}</span>
          </div>
          <div class="leader">
            <span class="muted">{{ t('schedule.class') }}</span>
            <span class="leader__fill" aria-hidden="true" />
            <span>{{ spots(detail) }}</span>
          </div>
        </div>

        <p v-if="detail.status !== 'Scheduled'" class="cdet__status">
          <strong>{{ detail.status === 'Cancelled' ? t('schedule.cancelled') : t('schedule.changed') }}</strong>
          <template v-if="detail.note"> — {{ localized(detail.note) }}</template>
        </p>

        <div v-if="detail.status !== 'Cancelled'" class="sd-form__actions">
          <button type="button" class="btn" @click="reserveFromDetail(detail)">
            <Icon name="ph:chat-circle-text-duotone" /> {{ t('schedule.reserveClass') }}
          </button>
          <a v-if="links" :href="links.zalo" target="_blank" rel="noopener"><Icon name="simple-icons:zalo" size="1.4em" /> {{ t('pricing.askZalo') }}</a>
        </div>
      </div>
    </SiteDialog>
  </div>
</template>

<style scoped>
.week { display: grid; gap: 1rem; min-width: 0; }
.week__bar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem 1.5rem; }
.week__nav { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.week__range { font-size: 1.05rem; min-width: 12ch; text-align: center; font-variant-numeric: tabular-nums; }
.week__step {
  display: grid; place-items: center; width: 2.25rem; height: 2.25rem; font-size: 1rem; cursor: pointer;
  color: var(--text); background: var(--surface); border: 1px solid var(--line); border-radius: 6px;
}
.week__step:hover { background: var(--bg-alt); }
.week__today { font: inherit; font-size: 0.85rem; color: var(--text); background: none; border: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--accent); text-underline-offset: 0.25em; }

.week__tools { display: flex; flex-wrap: wrap; align-items: center; gap: 0.65rem; }
.week__view { display: none; border: 1px solid var(--line); border-radius: 6px; overflow: hidden; background: var(--surface); }
.week__view button {
  display: inline-flex; align-items: center; gap: 0.35rem; font: inherit; font-size: 0.84rem;
  color: var(--muted); background: none; border: 0; padding: 0.42rem 0.75rem; cursor: pointer;
}
.week__view button + button { border-left: 1px solid var(--line); }
.week__view button[aria-pressed='true'] { background: var(--bg-alt); color: var(--text); font-weight: 600; }
.week__coach select {
  font: inherit; font-size: 0.88rem; color: var(--text); background: var(--surface);
  border: 1px solid var(--line); border-radius: 6px; padding: 0.42rem 0.75rem; min-width: 10.5rem;
}

.legend { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem 0.65rem; font-size: 0.85rem; }
.legend__hint { font-size: 0.82rem; }
.legend__btn {
  display: inline-flex; align-items: center; gap: 0.4rem; font: inherit; font-size: 0.84rem;
  color: var(--text); background: var(--surface); border: 1px solid var(--line); border-radius: 999px;
  padding: 0.25rem 0.7rem; cursor: pointer; transition: opacity 0.15s ease, border-color 0.15s ease;
}
.legend__btn i { width: 0.7rem; height: 0.7rem; border-radius: 50%; }
.legend__btn.is-on { border-color: var(--accent); background: color-mix(in srgb, var(--accent) 12%, var(--surface)); font-weight: 600; }
.legend__btn.is-dim { opacity: 0.5; }

/* ── Desktop Compact Weekly Editorial Board ── */
.wboard {
  display: none;
  grid-template-columns: repeat(7, minmax(0, 1fr));
  border: 1px solid var(--line);
  border-top: 3px solid var(--accent);
  border-radius: 2px 2px var(--radius) var(--radius);
  background: var(--surface);
  box-shadow: var(--shadow);
  overflow: hidden;
  transition: opacity 0.2s ease;
}
.wboard.is-loading { opacity: 0.5; }
.wcol { display: grid; grid-template-rows: auto 1fr; border-right: 1px solid var(--line); min-width: 0; }
.wcol:last-child { border-right: 0; }
.wcol.is-today { background: color-mix(in srgb, var(--accent) 11%, var(--surface)); box-shadow: inset 0 0 0 2px var(--accent); position: relative; z-index: 1; }
.wcol.is-sun:not(.is-today) { background: color-mix(in srgb, #c0392b 4.5%, var(--surface)); }
.wcol.is-past { opacity: 0.76; }
.wcol.is-closed { background: repeating-linear-gradient(135deg, var(--bg-alt) 0 8px, transparent 8px 16px), var(--surface); }

.wcol__head {
  padding: 0.65rem 0.6rem 0.55rem;
  border-bottom: 1px solid var(--line);
  background: var(--bg-alt);
  display: grid; gap: 0.12rem; align-content: start;
}
.wcol.is-today .wcol__head { background: color-mix(in srgb, var(--accent) 16%, var(--surface)); box-shadow: 0 3px 0 var(--accent) inset; }
.wcol.is-sun:not(.is-today) .wcol__head { background: color-mix(in srgb, #c0392b 8%, var(--bg-alt)); }
.wcol.is-sun .wcol__day, .wcol.is-sun .wcol__date { color: #b53a2d; }
html.dark .wcol.is-sun .wcol__day, html.dark .wcol.is-sun .wcol__date { color: #e87a6e; }

.wcol__top { display: flex; align-items: center; justify-content: space-between; gap: 0.3rem; }
.wcol__day { font-weight: 600; font-size: 0.92rem; }
.wcol__badge {
  font-size: 0.64rem; font-weight: 700; letter-spacing: 0.05em; text-transform: uppercase;
  padding: 0.08rem 0.42rem; border-radius: 999px; background: var(--accent); color: #fff; white-space: nowrap;
}
html.dark .wcol__badge { color: #141916; }
.wcol.is-sun.is-today .wcol__badge { background: #b53a2d; color: #fff; }
.wcol__sub { display: flex; align-items: center; justify-content: space-between; gap: 0.3rem; }
.wcol__date { font-size: 0.8rem; color: var(--muted); font-variant-numeric: tabular-nums; }
.wcol__now {
  font-size: 0.7rem; font-weight: 600; font-variant-numeric: tabular-nums;
  color: var(--accent); background: color-mix(in srgb, var(--accent) 12%, var(--surface));
  padding: 0.02rem 0.35rem; border-radius: 4px;
}
.wcol__hours { font-size: 0.74rem; color: var(--muted); font-variant-numeric: tabular-nums; }

.wcol__body { padding: 0.55rem 0.5rem; display: grid; gap: 0.5rem; align-content: start; min-height: 8.5rem; }
.wcol__closed {
  display: flex; align-items: center; gap: 0.25rem; padding: 0.35rem 0.45rem;
  border-radius: 4px; border: 1px solid var(--line); background: var(--surface); font-size: 0.78rem; color: #b53a2d;
}
.wcol__rest { font-size: 0.78rem; color: var(--muted); padding: 0.25rem 0.15rem; opacity: 0.8; }

.wslot {
  width: 100%; text-align: left; font: inherit; color: var(--text); cursor: pointer;
  background: color-mix(in srgb, var(--cls-color) 13%, var(--bg));
  border: 1px solid color-mix(in srgb, var(--cls-color) 42%, var(--line));
  border-left: 4px solid var(--cls-color);
  border-radius: 5px;
  padding: 0.48rem 0.55rem;
  display: grid; gap: 0.14rem;
  transition: transform 0.12s ease, border-color 0.15s ease;
}
.wslot:hover { transform: translateY(-1px); border-color: var(--cls-color); }
.wslot__time { font-size: 0.74rem; font-weight: 600; color: var(--muted); font-variant-numeric: tabular-nums; }
.wslot__name { font-size: 0.86rem; line-height: 1.25; }
.wslot__meta { display: inline-flex; align-items: center; gap: 0.25rem; font-size: 0.75rem; color: var(--muted); }
.wslot__flag { font-size: 0.7rem; font-weight: 600; color: var(--accent); margin-top: 0.1rem; }
.wslot--cancelled { opacity: 0.55; border-style: dashed; background: var(--bg-alt); }
.wslot--cancelled .wslot__name, .wslot--cancelled .wslot__time { text-decoration: line-through; }
.wslot--changed { box-shadow: 0 0 0 1px var(--accent) inset; }

/* ── Desktop Agenda List View ── */
.agenda { display: none; padding-block: 0.25rem; transition: opacity 0.2s ease; }
.agenda.is-loading { opacity: 0.5; }
.agenda__row { display: grid; grid-template-columns: 12rem minmax(0, 1fr); gap: 0.75rem 1.5rem; padding-block: 0.9rem; border-bottom: 1px solid var(--line); align-items: start; }
.agenda__row:last-child { border-bottom: 0; }
.agenda__row.is-past { opacity: 0.72; }
.agenda__row.is-sun .agenda__name, .agenda__row.is-sun .agenda__date { color: #b53a2d; }
html.dark .agenda__row.is-sun .agenda__name, html.dark .agenda__row.is-sun .agenda__date { color: #e87a6e; }
.agenda__day { display: grid; gap: 0.1rem; }
.agenda__date, .agenda__hours { font-size: 0.82rem; font-variant-numeric: tabular-nums; }
.agenda__items { display: grid; gap: 0.5rem; }
.agenda__none { font-size: 0.88rem; padding-top: 0.15rem; }
.agenda__row.is-quiet { padding-block: 0.65rem; }

/* ── Mobile 7-day strip ── */
.mstrip-wrap { max-width: 100%; }
.mstrip-wrap :deep(.mstrip) { display: flex; align-items: stretch; gap: 0.35rem; padding: 2px 2px 0.3rem; }
.mstrip__all, .mstrip__day {
  flex: 0 0 auto; font: inherit; color: var(--text); background: var(--surface); border: 1px solid var(--line); border-radius: 6px;
  padding: 0.42rem 0.55rem; cursor: pointer; display: grid; justify-items: center; align-content: center; gap: 0.1rem; white-space: nowrap;
}
.mstrip__day { min-width: 3.85rem; }
.mstrip__all { font-size: 0.78rem; padding-inline: 0.7rem; font-weight: 500; }
.mstrip__w { font-size: 0.66rem; color: var(--muted); }
.mstrip__d { font-size: 0.78rem; font-variant-numeric: tabular-nums; }
.mstrip__dots { display: flex; gap: 2px; min-height: 5px; align-items: center; }
.mstrip__dots i { width: 5px; height: 5px; border-radius: 50%; }
.mstrip__day.is-today { border-color: var(--accent); background: color-mix(in srgb, var(--accent) 12%, var(--surface)); }
.mstrip__day.is-sun .mstrip__w, .mstrip__day.is-sun .mstrip__d { color: #b53a2d; }
html.dark .mstrip__day.is-sun .mstrip__w, html.dark .mstrip__day.is-sun .mstrip__d { color: #e87a6e; }
.mstrip__all.is-on, .mstrip__day.is-on { outline: 2px solid var(--accent); outline-offset: -1px; font-weight: 600; }

/* ── Mobile Day List ── */
.week__grid { display: grid; gap: 0.75rem; transition: opacity 0.2s ease; }
.week__grid.is-loading { opacity: 0.5; }
.day { background: var(--surface); border: 1px solid var(--line); border-radius: 6px; padding: 0.75rem; display: grid; gap: 0.5rem; align-content: start; }
.day--today { border-color: var(--accent); box-shadow: 0 3px 0 var(--accent) inset, 0 0 18px -6px var(--glow); background: color-mix(in srgb, var(--accent) 6%, var(--surface)); }
.day--sun:not(.day--today) { border-color: color-mix(in srgb, #c0392b 35%, var(--line)); background: color-mix(in srgb, #c0392b 4%, var(--surface)); }
.day--sun .day__name, .day--sun .day__date { color: #b53a2d; }
html.dark .day--sun .day__name, html.dark .day--sun .day__date { color: #e87a6e; }
.day--past { opacity: 0.68; }
.day--closed { background: repeating-linear-gradient(135deg, var(--bg-alt) 0 8px, transparent 8px 16px), var(--surface); }
.day__head { display: flex; flex-wrap: wrap; align-items: baseline; gap: 0.1rem 0.5rem; padding-bottom: 0.4rem; border-bottom: 1px solid var(--line); }
.day__name { font-weight: 600; white-space: nowrap; }
.day__date { color: var(--muted); font-size: 0.85rem; font-variant-numeric: tabular-nums; }
.day__hours { flex-basis: 100%; font-size: 0.75rem; font-variant-numeric: tabular-nums; }
.day__badge { font-size: 0.68rem; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; padding: 0.05rem 0.45rem; border-radius: 999px; background: var(--accent); color: #fff; }
html.dark .day__badge { color: #141916; }
.day--sun.day--today .day__badge { background: #b53a2d; color: #fff; }
.day__closed { display: flex; align-items: center; gap: 0.35rem; font-size: 0.9rem; color: #b53a2d; }
.day__none { font-size: 0.85rem; }

.cls {
  width: 100%; text-align: left; font: inherit; color: inherit; cursor: pointer;
  background: color-mix(in srgb, var(--cls-color) 10%, var(--bg));
  border: 1px solid color-mix(in srgb, var(--cls-color) 35%, var(--line));
  border-left: 4px solid var(--cls-color); border-radius: 5px;
  padding: 0.5rem 0.7rem; display: grid; gap: 0.12rem;
}
.cls--row { display: flex; flex-wrap: wrap; align-items: center; gap: 0.35rem 1rem; }
.cls--row .cls__time { min-width: 7.5rem; }
.cls--row .cls__meta { margin-left: auto; }
.cls:hover { border-color: var(--cls-color); }
.cls__time { font-size: 0.82rem; font-variant-numeric: tabular-nums; color: var(--muted); }
.cls__name { font-weight: 600; line-height: 1.3; }
.cls__meta { display: flex; flex-wrap: wrap; gap: 0.15rem 0.75rem; font-size: 0.82rem; }
.cls__meta span { display: inline-flex; align-items: center; gap: 0.25rem; }
.cls__status { font-size: 0.8rem; color: var(--accent); font-weight: 500; }
.cls--cancelled { opacity: 0.6; border-left-color: var(--line); background: var(--bg-alt); }
.cls--cancelled .cls__name, .cls--cancelled .cls__time { text-decoration: line-through; color: var(--muted); }
.week__empty { margin-top: 0.25rem; }

.week__foot {
  display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem 1rem;
  padding-top: 0.75rem; border-top: 1px solid var(--line); font-size: 0.9rem;
}
.week__foot p { display: inline-flex; align-items: center; gap: 0.45rem; }
.week__cta {
  display: inline-flex; align-items: center; gap: 0.35rem; font: inherit; font-weight: 600;
  color: var(--text); background: none; border: 0; padding: 0; cursor: pointer;
  text-decoration: underline; text-decoration-color: var(--accent); text-underline-offset: 0.25em;
}

.cdet { display: grid; gap: 0.9rem; }
.cdet__head { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.cdet__dot { width: 0.85rem; height: 0.85rem; border-radius: 50%; flex-shrink: 0; }
.cdet__meta { padding-block: 0.5rem 0.25rem; }
.cdet__status { color: var(--accent); font-size: 0.92rem; }

/* Phones: a day without group classes stays in the list (so no day looks missing), just shorter. */
@media (max-width: 899px) {
  .day--empty { padding-block: 0.6rem; gap: 0.25rem; }
}
@media (min-width: 900px) {
  .week__view { display: inline-flex; }
  .wboard { display: grid; }
  .agenda { display: block; }
  .mstrip-wrap, .week__grid { display: none; }
}
</style>
