// Everything that follows the Vietnamese lunar calendar (UTC+7): these days move every year.
// Not taken from a Chinese calendar on purpose: the two can differ by a day, and do in 2030 (Tết is 2 February,
// Chinese New Year 3 February). Worked out by astronomy up to 2050; a year past the end simply has no lunar days.
const FIRST_YEAR = 2027
const byYear = (days: string) => Object.fromEntries(days.split(' ').map((day, i) => [FIRST_YEAR + i, `${FIRST_YEAR + i}-${day}`])) as Record<number, string>

/** Mùng 1 Tết. */
export const tetDays = byYear('02-06 01-26 02-13 02-02 01-23 02-11 01-31 02-19 02-08 01-28 02-15 02-04 01-24 02-12 02-01 01-22 02-10 01-30 02-17 02-06 01-26 02-14 02-02 01-23')
/** Giỗ Tổ Hùng Vương, 10th day of the third lunar month. */
export const hungVuongDays = byYear('04-16 04-04 04-23 04-12 04-01 04-19 04-09 04-28 04-17 04-06 04-24 04-13 04-03 04-20 04-10 04-29 04-19 04-07 04-26 04-15 04-04 04-22 04-11 04-01')

// The year's name (Đinh Mùi) repeats every 60 years: ten "can" and twelve "chi", each chi with its animal.
// The Vietnamese animals: a buffalo for Sửu and a cat for Mão, where the Chinese have an ox and a rabbit.
const can = ['Canh', 'Tân', 'Nhâm', 'Quý', 'Giáp', 'Ất', 'Bính', 'Đinh', 'Mậu', 'Kỷ']
const chi = [
  ['Thân', 'monkey'], ['Dậu', 'rooster'], ['Tuất', 'dog'], ['Hợi', 'pig'], ['Tý', 'rat'], ['Sửu', 'buffalo'],
  ['Dần', 'tiger'], ['Mão', 'cat'], ['Thìn', 'dragon'], ['Tỵ', 'snake'], ['Ngọ', 'horse'], ['Mùi', 'goat'],
] as const
export type Zodiac = (typeof chi)[number][1]

/** The lunar year that starts with Tết in this calendar year. */
export const lunarYear = (year: number): { name: string, animal: Zodiac } => {
  const [branch, animal] = chi[year % 12]!
  return { name: `${can[year % 10]} ${branch}`, animal }
}

export const addDays = (date: string, days: number) => {
  const d = new Date(`${date}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  return d.toISOString().slice(0, 10)
}

export interface Holiday { date: string, vi: string, en: string, zh: string }

/** Vietnam's public holidays in the 12 months from a day (Labour Code, article 112, with the two days added in 2026). */
export function publicHolidays(from: string): Holiday[] {
  const first = Number(from.slice(0, 4))
  const until = `${first + 1}${from.slice(4)}`
  return [first, first + 1].flatMap((year) => {
    const tet = tetDays[year]
    const hungVuong = hungVuongDays[year]
    return [
      { date: `${year}-01-01`, vi: 'Tết Dương lịch', en: 'New Year\'s Day', zh: '元旦' },
      ...(tet
        ? [
            { date: addDays(tet, -1), vi: 'Nghỉ Tết (giao thừa)', en: 'Tết Eve', zh: '越南春节除夕' },
            ...['一', '二', '三', '四', '五'].map((n, i) => ({ date: addDays(tet, i), vi: `Nghỉ Tết (Mùng ${i + 1})`, en: `Tết holiday (day ${i + 1})`, zh: `越南春节 初${n}` })),
          ]
        : []),
      ...(hungVuong ? [{ date: hungVuong, vi: 'Giỗ Tổ Hùng Vương (10/3 âm lịch)', en: 'Hùng Kings\' Commemoration Day', zh: '雄王祭祖节' }] : []),
      { date: `${year}-04-30`, vi: 'Ngày Thống nhất 30/4', en: 'Reunification Day', zh: '南方解放日' },
      { date: `${year}-05-01`, vi: 'Quốc tế Lao động 1/5', en: 'Labour Day', zh: '劳动节' },
      { date: `${year}-07-27`, vi: 'Ngày Tổ quốc tri ân 27/7', en: 'War Invalids and Martyrs Day', zh: '荣军烈士节' },
      { date: `${year}-09-02`, vi: 'Quốc khánh 2/9', en: 'National Day', zh: '国庆节' },
      { date: `${year}-11-24`, vi: 'Ngày Văn hóa Việt Nam 24/11', en: 'Vietnam Culture Day', zh: '越南文化日' },
    ]
  }).filter(h => h.date >= from && h.date < until).sort((a, b) => a.date.localeCompare(b.date))
}
