import { gymToday, seasonOn } from '~/utils/season'

/** Today's seasonal look. Add ?ngay=2027-02-06 to any public page to see how it will look on that day. */
export function useSeason() {
  const route = useRoute()
  // Decided on the server and reused in the browser, so both render the same page around midnight.
  const today = useState('gym-today', gymToday)
  return computed(() => {
    const asked = String(route.query.ngay ?? '')
    return seasonOn(/^\d{4}-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])$/.test(asked) ? asked : today.value)
  })
}
