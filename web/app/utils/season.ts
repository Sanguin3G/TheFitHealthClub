// Which seasonal look the home page wears on a given day. Everything switches by date; nobody has to remember it.
// The owner can change dates, words and effects per look in the admin (Thông tin chung → Giao diện theo mùa);
// anything left empty there follows the defaults below.
import type { SeasonKey, SeasonLook } from '~/types/site'
import type { Zodiac } from './lunar'
import { addDays } from '~/composables/useFormat'
import { hungVuongDays, lunarYear, tetDays } from './lunar'

export type SeasonTheme = 'winter' | 'tet' | 'women' | 'men' | 'summer' | 'noel' | 'newyear' | 'national'

interface SeasonDefault {
  key: SeasonKey
  theme: SeasonTheme
  /** First and last day as MM-DD. Lunar days move every year, so they count days around the day itself (movingDays). */
  from?: string
  until?: string
  /** Has a greeting of its own in the locale files ("season.<key>"). */
  greets: boolean
}

export interface Season {
  key: SeasonKey
  theme: SeasonTheme
  greets: boolean
  params: Record<string, string | number>
  look?: SeasonLook
  /** Tết only: the animal of the year that starts. */
  animal?: Zodiac
}

// In order of importance: when dates overlap, the first one wins.
// The women's days and Men's Day get the same six days and the same amount of decoration.
export const seasonDefaults: SeasonDefault[] = [
  { key: 'tet', theme: 'tet', greets: true },
  { key: 'hungvuong', theme: 'national', greets: true },
  { key: 'women83', theme: 'women', from: '03-03', until: '03-08', greets: true },
  { key: 'april30', theme: 'national', from: '04-27', until: '05-01', greets: true },
  { key: 'quockhanh', theme: 'national', from: '08-27', until: '09-03', greets: true },
  { key: 'women2010', theme: 'women', from: '10-15', until: '10-20', greets: true },
  { key: 'men1911', theme: 'men', from: '11-14', until: '11-19', greets: true },
  { key: 'newyear', theme: 'newyear', from: '01-01', until: '01-03', greets: true },
  { key: 'noel', theme: 'noel', from: '12-12', until: '12-26', greets: true },
  // The weather in Quảng Ninh, not the calendar: a long summer and a short, mild winter.
  { key: 'summer', theme: 'summer', from: '05-02', until: '09-30', greets: false },
  { key: 'winter', theme: 'winter', from: '12-15', until: '01-31', greets: false },
]

export type MovingKey = 'tet' | 'hungvuong'

export const movingDays: Record<MovingKey, { before: number, after: number, dates: Record<number, string> }> = {
  // Until mùng 7, when the Tết pole traditionally comes down.
  tet: { before: 21, after: 6, dates: tetDays },
  hungvuong: { before: 3, after: 0, dates: hungVuongDays },
}
export const isMoving = (key: SeasonKey): key is MovingKey => key in movingDays

/** Today at the gym (UTC+7), as YYYY-MM-DD, wherever the server or visitor is. */
export const gymToday = () => new Date(Date.now() + 7 * 3_600_000).toISOString().slice(0, 10)

/** The day itself with the look's first and last day in a year, or null when the calendar doesn't reach that far. */
export function movingRange(key: MovingKey, year: number, look?: SeasonLook) {
  const { before, after, dates } = movingDays[key]
  const date = dates[year]
  return date ? { date, from: addDays(date, -(look?.daysBefore ?? before)), until: addDays(date, look?.daysAfter ?? after) } : null
}

/** What the greeting fills in: the year, and for Tết its name and animal. */
const yearOf = (key: SeasonKey, year: number): Pick<Season, 'params' | 'animal'> => {
  if (key !== 'tet') return { params: { year } }
  const { name, animal } = lunarYear(year)
  return { animal, params: { name, year } }
}

export function seasonOn(date: string, looks: SeasonLook[] = []): Season | null {
  const year = Number(date.slice(0, 4))
  const day = date.slice(5) // MM-DD
  for (const { key, theme, greets, ...dates } of seasonDefaults) {
    const look = looks.find(x => x.key === key)
    if (look && !look.enabled) continue
    if (isMoving(key)) {
      const range = movingRange(key, year, look)
      if (range && date >= range.from && date <= range.until) return { key, theme, greets, look, ...yearOf(key, year) }
      continue
    }
    const from = look?.from ?? dates.from!
    const until = look?.until ?? dates.until!
    // from after until = runs over New Year (winter).
    const inside = from <= until ? day >= from && day <= until : day >= from || day <= until
    if (!inside) continue
    // Winter ends for good once Tết has passed, even when Tết comes early, unless the owner chose the dates.
    const tet = movingDays.tet.dates[year]
    if (key === 'winter' && !look?.until && day <= until && tet && date > tet) continue
    // From December on, the greeting is for the year about to start.
    return { key, theme, greets, look, params: { year: key === 'newyear' && day > '06-30' ? year + 1 : year } }
  }
  return null
}

/** One look on its own, whatever the date and even when switched off: what the admin's "Xem thử" opens (?mua=tet). */
export function seasonPreview(key: string, today: string, looks: SeasonLook[] = []): Season | null {
  const found = seasonDefaults.find(x => x.key === key)
  if (!found) return null
  const look = looks.find(x => x.key === key)
  let year = Number(today.slice(0, 4))
  if (isMoving(found.key) && today > (movingRange(found.key, year, look)?.until ?? '')) year++ // the coming one, not the one that has passed
  if (key === 'newyear' && today.slice(5) > '06-30') year++
  return { key: found.key, theme: found.theme, greets: found.greets, look, ...yearOf(found.key, year) }
}
