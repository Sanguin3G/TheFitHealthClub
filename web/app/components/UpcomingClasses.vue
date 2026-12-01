<script setup lang="ts">
import type { Site } from '~/types/site'

// Home preview: the next few classes from today.
const props = defineProps<{ site: Site, limit?: number }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const from = ref(vnToday())
const { data } = await useSchedule(from, 14)

const upcoming = computed(() => (data.value?.classes ?? [])
  .filter(c => c.status !== 'Cancelled')
  .slice(0, props.limit ?? 3))
const typeName = (id: number) => localized(props.site.classTypes.find(c => c.id === id)?.name)
const coachName = (id: number | null) => props.site.coaches.find(c => c.id === id)?.name
</script>

<template>
  <p v-if="!upcoming.length" class="muted">{{ t('schedule.emptyWeek') }}</p>
  <div v-else class="board">
    <div v-for="c in upcoming" :key="`${c.slotId}-${c.date}`" class="leader">
      <span class="muted when">{{ fmt.day(dayOf(c.date)) }} {{ fmt.date(c.date) }} · {{ fmt.hhmm(c.start) }}</span>
      <span>{{ typeName(c.classTypeId) }}</span>
      <span class="leader__fill" aria-hidden="true" />
      <span class="muted">{{ coachName(c.coachId) }}</span>
    </div>
  </div>
</template>

<style scoped>
.when { min-width: 9.5rem; font-variant-numeric: tabular-nums; }
@media (max-width: 479px) { .leader { flex-wrap: wrap; } .when { min-width: 100%; } }
</style>
