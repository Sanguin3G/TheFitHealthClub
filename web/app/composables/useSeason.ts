import type { SeasonLook } from '~/types/site'
import { gymToday, seasonOn, seasonPreview } from '~/utils/season'

/**
 * Today's seasonal look, with the owner's settings from the admin.
 * On the home page, ?ngay=2027-02-06 shows that day, and ?mua=tet shows one look even when it is switched off.
 */
export function useSeason(looks: MaybeRefOrGetter<SeasonLook[] | undefined>) {
  const route = useRoute()
  // Decided on the server and reused in the browser, so both render the same page around midnight.
  const today = useState('gym-today', gymToday)
  return computed(() => {
    const own = toValue(looks) ?? []
    if (route.query.mua) return seasonPreview(String(route.query.mua), today.value, own)
    const asked = String(route.query.ngay ?? '')
    return seasonOn(/^\d{4}-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])$/.test(asked) ? asked : today.value, own)
  })
}

/** The season's small pieces: what the logo wears, and the colour and motif that links and titles pick up (main.css). */
export function useSeasonAccents(looks: MaybeRefOrGetter<SeasonLook[] | undefined>) {
  const season = useSeason(looks)
  // Nothing until the owner's settings are in, so a look they switched off never flashes by.
  const accents = computed(() => (toValue(looks) && season.value && season.value.look?.accents !== false ? season.value.theme : undefined))
  useHead({ htmlAttrs: { 'data-season': accents } })
  return { season, accents }
}
