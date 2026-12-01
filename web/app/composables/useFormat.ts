import type { Day } from '~/types/site'

export const DAYS: Day[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

const vnd = new Intl.NumberFormat('vi-VN')

export function useFormat() {
  const { t } = useI18n()
  return {
    /** "07:00:00" → "07:00" */
    hhmm: (time: string | null | undefined) => time?.slice(0, 5) ?? '',
    /** null → "Liên hệ" (contact us) */
    price: (value: number | null) => (value == null ? t('prices.contact') : `${vnd.format(value)}₫`),
    day: (day: Day) => t(`days.${day}`),
  }
}
