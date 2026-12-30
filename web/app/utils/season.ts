// Which seasonal look the public site wears on a given day. Everything switches by date; nobody has to remember it.
export type SeasonTheme = 'winter' | 'tet' | 'women' | 'men' | 'summer'
export interface Season {
  theme: SeasonTheme
  /** Key under "season" in the locale files: the greeting written over the home page photo. */
  greeting?: 'tet' | 'women83' | 'women2010' | 'men1911'
  params?: Record<string, string | number>
}

// First day of Tết by the Vietnamese calendar (UTC+7). Not taken from a Chinese calendar on purpose:
// the two can differ by a day, and do in 2030 (Tết is 2 February, Chinese New Year 3 February).
const tetDays: Record<number, { date: string, name: string }> = {
  2027: { date: '2027-02-06', name: 'Đinh Mùi' },
  2028: { date: '2028-01-26', name: 'Mậu Thân' },
  2029: { date: '2029-02-13', name: 'Kỷ Dậu' },
  2030: { date: '2030-02-02', name: 'Canh Tuất' },
  2031: { date: '2031-01-23', name: 'Tân Hợi' },
  2032: { date: '2032-02-11', name: 'Nhâm Tý' },
  2033: { date: '2033-01-31', name: 'Quý Sửu' },
}
const DAYS_BEFORE_TET = 21
const DAYS_AFTER_TET = 6 // mùng 7, when the Tết pole traditionally comes down

const addDays = (date: string, days: number) => {
  const d = new Date(`${date}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

/** Today at the gym (UTC+7), as YYYY-MM-DD, wherever the server or visitor is. */
export const gymToday = () => new Date(Date.now() + 7 * 3_600_000).toISOString().slice(0, 10)

export function seasonOn(date: string): Season | null {
  const year = Number(date.slice(0, 4))
  const day = date.slice(5) // MM-DD

  const tet = tetDays[year]
  if (tet && date >= addDays(tet.date, -DAYS_BEFORE_TET) && date <= addDays(tet.date, DAYS_AFTER_TET))
    return { theme: 'tet', greeting: 'tet', params: { name: tet.name, year } }

  // The women's days and Men's Day get the same six days and the same amount of decoration.
  if (day >= '03-03' && day <= '03-08') return { theme: 'women', greeting: 'women83' }
  if (day >= '10-15' && day <= '10-20') return { theme: 'women', greeting: 'women2010' }
  if (day >= '11-14' && day <= '11-19') return { theme: 'men', greeting: 'men1911' }
  if (day >= '06-01' && day <= '08-31') return { theme: 'summer' }
  // Winter ends for good once Tết has passed, even when Tết comes early.
  if (day >= '12-01' || (day <= '01-31' && !(tet && date > tet.date))) return { theme: 'winter' }
  return null
}
