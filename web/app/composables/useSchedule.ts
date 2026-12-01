import type { ScheduleWeek } from '~/types/site'

/** Dated classes for a range, from the API's /schedule endpoint. */
export function useSchedule(from: Ref<string>, days = 7) {
  return useFetch<ScheduleWeek>('/api/public/schedule', {
    key: computed(() => `schedule-${from.value}-${days}`),
    query: computed(() => ({ from: from.value, days })),
  })
}
