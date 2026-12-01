import type { Day } from '~/types/site'

export const DAYS: Day[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']
const JS_DAYS: Day[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']

const vnd = new Intl.NumberFormat('vi-VN')

/** Today's date in Vietnam as YYYY-MM-DD, regardless of the visitor's timezone. */
export function vnToday(): string {
  return new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Ho_Chi_Minh' }).format(new Date())
}

/** Date-only arithmetic on YYYY-MM-DD strings (UTC, so no DST surprises). */
export function addDays(iso: string, days: number): string {
  const d = new Date(`${iso}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

export function mondayOf(iso: string): string {
  const day = new Date(`${iso}T00:00:00Z`).getUTCDay()
  return addDays(iso, day === 0 ? -6 : 1 - day)
}

export function dayOf(iso: string): Day {
  return JS_DAYS[new Date(`${iso}T00:00:00Z`).getUTCDay()]!
}

export function useFormat() {
  const { t } = useI18n()
  return {
    /** "07:00:00" → "07:00" */
    hhmm: (time: string | null | undefined) => time?.slice(0, 5) ?? '',
    /** null → "Liên hệ" (contact us) */
    price: (value: number | null) => (value == null ? t('prices.contact') : `${vnd.format(value)}₫`),
    day: (day: Day) => t(`days.${day}`),
    /** "2026-12-07" → "07/12" (or "07/12/2026" with year) */
    date: (iso: string | null | undefined, withYear = false) => {
      if (!iso) return ''
      const [y, m, d] = iso.split('-')
      return withYear ? `${d}/${m}/${y}` : `${d}/${m}`
    },
  }
}
