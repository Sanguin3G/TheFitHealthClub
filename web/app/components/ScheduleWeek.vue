<script setup lang="ts">
import type { Session } from '~/types/site'

// Weekly timetable grouped by day. `limit` shows only the first N sessions overall (home preview).
const props = defineProps<{ schedule: Session[], limit?: number }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const byDay = computed(() => {
  const visible = props.schedule.slice(0, props.limit ?? 999)
  return DAYS
    .map(d => ({ day: d, sessions: visible.filter(s => s.day === d) }))
    .filter(g => g.sessions.length)
})
</script>

<template>
  <p v-if="!byDay.length" class="muted">{{ t('schedule.empty') }}</p>
  <div v-else class="columns">
    <div v-for="group in byDay" :key="group.day" class="board">
      <h3 class="group__title">{{ fmt.day(group.day) }}</h3>
      <div v-for="s in group.sessions" :key="s.id" class="leader">
        <span class="muted time">{{ fmt.hhmm(s.startTime) }}</span>
        <span>{{ localized(s.name) }}</span>
        <span class="leader__fill" aria-hidden="true" />
        <span class="muted">{{ t('schedule.capacity', { n: s.capacity }) }}</span>
      </div>
    </div>
  </div>
</template>

<style scoped>
.time { min-width: 3rem; font-variant-numeric: tabular-nums; }
</style>
