<script setup lang="ts">
import type { LocalizedText, SeasonKey, SeasonLook } from '~/types/site'
import type { Zodiac } from '~/utils/lunar'
import { lunarYear } from '~/utils/lunar'
import { isMoving, movingDays, movingRange, seasonDefaults, seasonOn } from '~/utils/season'

// Seasonal looks of the home page: on/off, dates, greeting and effects for each one.
// Only looks the owner changed are stored; the rest follow the website's defaults.
// Saved with the rest of the page (the bar at the bottom).
const looks = defineModel<SeasonLook[]>({ required: true })

const nextYear = Number(vnToday().slice(0, 4)) + (vnToday().slice(5) > '06-30' ? 1 : 0)
// Tết: the name and animal of the year that starts, for the next one coming up.
const tetYear = vnToday() > (movingRange('tet', Number(vnToday().slice(0, 4)))?.until ?? '') ? Number(vnToday().slice(0, 4)) + 1 : Number(vnToday().slice(0, 4))
const animals: Record<Zodiac, string> = { rat: 'chuột', buffalo: 'trâu', tiger: 'hổ', cat: 'mèo', dragon: 'rồng', snake: 'rắn', horse: 'ngựa', goat: 'dê', monkey: 'khỉ', rooster: 'gà', dog: 'chó', pig: 'lợn' }
const info: Record<SeasonKey, { icon: string, name: string, art: string, falling?: string, logo: string, greeting?: string, wish?: string }> = {
  tet: { icon: 'ph:flower-duotone', name: 'Tết Nguyên đán', art: `Cành đào, bao lì xì in hình con giáp (Tết tới: ${animals[lunarYear(tetYear).animal]})`, falling: 'Cánh hoa rơi', logo: 'Cành đào, bao lì xì', greeting: `Chúc mừng năm mới ${lunarYear(tetYear).name} ${tetYear}`, wish: 'Chúc bạn và gia đình một cái Tết ấm áp, dồi dào sức khỏe.' },
  women83: { icon: 'ph:flower-tulip-duotone', name: 'Quốc tế Phụ nữ 8/3', art: 'Cành hồng, nơ', falling: 'Cánh hoa rơi', logo: 'Nơ', greeting: 'Mừng Ngày Quốc tế Phụ nữ 8/3', wish: 'Chúc các chị em luôn khỏe, đẹp và tự tin.' },
  women2010: { icon: 'ph:flower-tulip-duotone', name: 'Phụ nữ Việt Nam 20/10', art: 'Cành hồng, nơ', falling: 'Cánh hoa rơi', logo: 'Nơ', greeting: 'Mừng Ngày Phụ nữ Việt Nam 20/10', wish: 'Chúc các chị em luôn khỏe, đẹp và tự tin.' },
  men1911: { icon: 'ph:barbell-duotone', name: 'Quốc tế Nam giới 19/11', art: 'Cành nguyệt quế, huy chương vàng nữ thần Chiến thắng', logo: 'Vòng nguyệt quế', greeting: 'Mừng Ngày Quốc tế Nam giới 19/11', wish: 'Chúc các anh em luôn khỏe mạnh, bền bỉ và tự tin.' },
  summer: { icon: 'ph:sun-duotone', name: 'Mùa hè', art: 'Hoa phượng', falling: 'Cánh phượng rơi', logo: 'Nón lá' },
  hungvuong: { icon: 'ph:flower-lotus-duotone', name: 'Giỗ Tổ Hùng Vương', art: 'Trống đồng Đông Sơn, chim Lạc', logo: 'Hoa sen', greeting: 'Hướng về Giỗ Tổ Hùng Vương', wish: 'Dù ai đi ngược về xuôi, nhớ ngày Giỗ Tổ mùng mười tháng ba.' },
  april30: { icon: 'ph:grains-duotone', name: 'Lễ 30/4 và 1/5', art: 'Cò trắng, bông lúa chín', logo: 'Nón lá, tay vẫy cờ', greeting: 'Mừng lễ 30/4 và 1/5', wish: 'Chúc bạn và gia đình kỳ nghỉ lễ sum vầy, vui khỏe.' },
  quockhanh: { icon: 'ph:star-duotone', name: 'Quốc khánh 2/9', art: 'Cột cờ Hà Nội, pháo hoa', logo: 'Nón lá, tay vẫy cờ', greeting: 'Mừng Quốc khánh 2/9', wish: 'Chúc bạn và gia đình kỳ nghỉ lễ vui khỏe, trọn niềm tự hào.' },
  newyear: { icon: 'ph:sparkle-duotone', name: 'Năm mới (Tết Dương lịch)', art: 'Pháo hoa', logo: 'Mũ dự tiệc', greeting: `Chúc mừng năm mới ${nextYear}`, wish: 'Chúc bạn và gia đình một năm dồi dào sức khỏe, nhiều niềm vui.' },
  noel: { icon: 'ph:tree-evergreen-duotone', name: 'Giáng sinh', art: 'Cành thông, quả châu', falling: 'Tuyết rơi nhẹ', logo: 'Mũ Noel', greeting: 'Giáng sinh an lành', wish: 'Chúc bạn và gia đình một mùa lễ ấm áp, nhiều sức khỏe.' },
  winter: { icon: 'ph:leaf-duotone', name: 'Mùa đông', art: 'Lá bàng đỏ', falling: 'Lá bàng rơi', logo: 'Lá bàng đỏ' },
}

const stored = (key: SeasonKey) => looks.value.find(x => x.key === key)
const blank = (key: SeasonKey): SeasonLook => ({ key, enabled: true, showGreeting: true, falling: true, accents: true, from: null, until: null, daysBefore: null, daysAfter: null, title: null, wish: null })
const look = (key: SeasonKey) => stored(key) ?? blank(key)
function patch(key: SeasonKey, change: Partial<SeasonLook>) {
  looks.value = [...looks.value.filter(x => x.key !== key), { ...look(key), ...change }]
}
const reset = (key: SeasonKey) => { looks.value = looks.value.filter(x => x.key !== key) }

const showMore = ref(false)
const open = ref<SeasonKey | null>(null)
const any = computed({
  get: () => seasonDefaults.some(d => look(d.key).enabled),
  // All in one update: the model only refreshes on the next tick, so patching one by one would keep just the last.
  set: (enabled: boolean) => { looks.value = seasonDefaults.map(d => ({ ...look(d.key), enabled })) },
})

// Dates are stored as MM-DD and shown the Vietnamese way round.
const dm = (date: string) => date.slice(-5).split('-').reverse().join('/')
const thisYear = Number(vnToday().slice(0, 4))
function when(key: SeasonKey) {
  if (isMoving(key)) {
    const now = movingRange(key, thisYear, look(key))
    const range = now && now.until >= vnToday() ? now : movingRange(key, thisYear + 1, look(key))
    return range ? `${dm(range.from)} đến ${dm(range.until)}/${range.date.slice(0, 4)} (${key === 'tet' ? 'mùng 1' : 'mùng 10/3 âm'} là ${dm(range.date)})` : ''
  }
  return `${dm(dateOf(key, 'from'))} đến ${dm(dateOf(key, 'until'))}`
}
const dateOf = (key: SeasonKey, end: 'from' | 'until') => look(key)[end] ?? seasonDefaults.find(d => d.key === key)![end]!
const months = Array.from({ length: 12 }, (_, i) => ({ label: `Tháng ${i + 1}`, value: i + 1 }))
const daysIn = (month: number) => new Date(Date.UTC(2028, month, 0)).getUTCDate() // a leap year, so 29/02 is allowed
const dayOptions = (key: SeasonKey, end: 'from' | 'until') => Array.from({ length: daysIn(Number(dateOf(key, end).slice(0, 2))) }, (_, i) => ({ label: `${i + 1}`, value: i + 1 }))
const part = (key: SeasonKey, end: 'from' | 'until', which: 'day' | 'month') => Number(dateOf(key, end).slice(...(which === 'month' ? [0, 2] : [3, 5]) as [number, number]))
function setPart(key: SeasonKey, end: 'from' | 'until', which: 'day' | 'month', value: number) {
  const month = which === 'month' ? value : part(key, end, 'month')
  const day = Math.min(which === 'day' ? value : part(key, end, 'day'), daysIn(month))
  const other = end === 'from' ? 'until' : 'from'
  patch(key, { [end]: `${String(month).padStart(2, '0')}-${String(day).padStart(2, '0')}`, [other]: dateOf(key, other) })
}

// The folded summary: what the home page wears today, what comes next, and what the owner changed.
const now = computed(() => seasonOn(vnToday(), looks.value)?.key)
const next = computed(() => {
  const day = new Date(`${vnToday()}T00:00:00Z`)
  for (let i = 1, before = now.value; i <= 366; i++) {
    day.setUTCDate(day.getUTCDate() + 1)
    const date = day.toISOString().slice(0, 10)
    const key = seasonOn(date, looks.value)?.key
    if (key && key !== before) return `${info[key].name}, từ ${dm(date)}/${date.slice(0, 4)}`
    before = key
  }
  return ''
})
const names = (keys: SeasonKey[]) => keys.map(k => info[k].name).join(', ')
const off = computed(() => seasonDefaults.map(d => d.key).filter(k => !look(k).enabled))
const isChanged = (key: SeasonKey) => {
  const { enabled: _, ...mine } = look(key)
  const { enabled: __, ...plain } = blank(key)
  return (Object.keys(plain) as (keyof typeof plain)[]).some(k => JSON.stringify(mine[k] ?? null) !== JSON.stringify(plain[k]))
}
const changed = computed(() => seasonDefaults.map(d => d.key).filter(isChanged))
const setText = (key: SeasonKey, field: 'title' | 'wish', value: LocalizedText | null) => patch(key, { [field]: value })
</script>

<template>
  <div class="seasons">
    <div class="flag-row"><label><PToggleSwitch v-model="any" /> Tự trang trí theo mùa</label></div>
    <div class="adv-section">
      <div class="adv-head">
        <h3><Icon name="ph:sliders-horizontal-duotone" /> Các mùa & ngày lễ</h3>
        <PButton type="button" :label="showMore ? 'Thu gọn' : 'Tùy chỉnh thêm'" size="small" severity="secondary" outlined :aria-expanded="showMore" @click="showMore = !showMore">
          <template #icon><Icon :name="showMore ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
        </PButton>
      </div>
      <ul class="summary-list">
        <li><Icon :name="now ? info[now].icon : 'ph:house-duotone'" /><div><strong>Hôm nay:</strong> {{ now ? info[now].name : 'Giao diện thường' }}<template v-if="next"> · <strong>Tiếp theo:</strong> {{ next }}</template>.</div></li>
        <li v-if="off.length"><Icon name="ph:eye-slash-duotone" /><div><strong>Đang tắt:</strong> {{ names(off) }}.</div></li>
        <li v-if="changed.length"><Icon name="ph:pencil-simple-duotone" /><div><strong>Đã tùy chỉnh:</strong> {{ names(changed) }}.</div></li>
      </ul>

      <div v-if="showMore" class="adv-body">
        <ul class="seasons__list">
          <li v-for="d in seasonDefaults" :key="d.key" :class="{ 'is-off': !look(d.key).enabled }">
            <div class="seasons__row">
              <PToggleSwitch :model-value="look(d.key).enabled" :input-id="`season-${d.key}`" @update:model-value="patch(d.key, { enabled: $event })" />
              <Icon :name="info[d.key].icon" class="seasons__icon" />
              <label :for="`season-${d.key}`"><strong>{{ info[d.key].name }}</strong><span class="muted">{{ when(d.key) }}</span></label>
              <PButton type="button" :label="open === d.key ? 'Thu gọn' : 'Tùy chỉnh'" size="small" severity="secondary" text :aria-expanded="open === d.key" @click="open = open === d.key ? null : d.key">
                <template #icon><Icon :name="open === d.key ? 'ph:caret-up' : 'ph:caret-down'" /></template>
              </PButton>
            </div>

            <div v-if="open === d.key" class="adv-body seasons__body">
              <div v-if="isMoving(d.key)" class="form-grid form-grid--2">
                <AdminField :label="d.key === 'tet' ? 'Bắt đầu trước mùng 1 (ngày)' : 'Bắt đầu trước ngày giỗ (ngày)'"><PInputNumber :model-value="look(d.key).daysBefore ?? movingDays[d.key].before" :min="0" :max="60" show-buttons fluid @update:model-value="patch(d.key, { daysBefore: $event })" /></AdminField>
                <AdminField :label="d.key === 'tet' ? 'Kết thúc sau mùng 1 (ngày)' : 'Kết thúc sau ngày giỗ (ngày)'" :hint="d.key === 'tet' ? '6 ngày = hết mùng 7.' : '0 = hết đúng ngày giỗ.'"><PInputNumber :model-value="look(d.key).daysAfter ?? movingDays[d.key].after" :min="0" :max="30" show-buttons fluid @update:model-value="patch(d.key, { daysAfter: $event })" /></AdminField>
              </div>
              <div v-else class="form-grid form-grid--2">
                <AdminField v-for="end in (['from', 'until'] as const)" :key="end" :label="end === 'from' ? 'Từ ngày' : 'Đến hết ngày'">
                  <div class="seasons__date">
                    <PSelect :model-value="part(d.key, end, 'day')" :options="dayOptions(d.key, end)" option-label="label" option-value="value" aria-label="Ngày" @update:model-value="setPart(d.key, end, 'day', $event)" />
                    <PSelect :model-value="part(d.key, end, 'month')" :options="months" option-label="label" option-value="value" aria-label="Tháng" @update:model-value="setPart(d.key, end, 'month', $event)" />
                  </div>
                </AdminField>
              </div>
    
              <div class="flag-row"><label v-if="info[d.key].falling"><PToggleSwitch :model-value="look(d.key).falling" @update:model-value="patch(d.key, { falling: $event })" /> {{ info[d.key].falling }}</label>
                <label><PToggleSwitch :model-value="look(d.key).accents" @update:model-value="patch(d.key, { accents: $event })" /> {{ info[d.key].logo }} trên logo, gạch chân link theo mùa</label>
              <label><PToggleSwitch :model-value="look(d.key).showGreeting" @update:model-value="patch(d.key, { showGreeting: $event })" /> Hiện lời chúc trên ảnh bìa</label></div>
              <div v-if="look(d.key).showGreeting" class="form-grid">
                <LocalizedField :model-value="look(d.key).title ?? null" label="Lời chúc" :hint="d.greets ? `Để trống để dùng lời có sẵn: &quot;${info[d.key].greeting}&quot;${['tet', 'newyear'].includes(d.key) ? ' (năm tự đổi; lời tự viết thì không)' : ''}. Nên ngắn, dưới 40 ký tự.` : 'Mùa này không có lời chúc sẵn. Để trống thì không hiện.'" @update:model-value="setText(d.key, 'title', $event)" />
                <LocalizedField :model-value="look(d.key).wish ?? null" label="Dòng nhỏ bên dưới" :hint="d.greets ? `Để trống để dùng lời có sẵn: &quot;${info[d.key].wish}&quot;` : 'Không bắt buộc.'" @update:model-value="setText(d.key, 'wish', $event)" />
              </div>
              <p class="muted">Hình trang trí: {{ info[d.key].art }}. Lưu trước rồi bấm Xem thử để thấy thay đổi.</p>
              <div class="seasons__foot">
                <a :href="`/?mua=${d.key}`" target="_blank" rel="noopener"><Icon name="ph:eye" /> Xem thử</a>
                <PButton v-if="stored(d.key)" type="button" label="Về mặc định" size="small" severity="secondary" text @click="reset(d.key)"><template #icon><Icon name="ph:arrow-counter-clockwise" /></template></PButton>
              </div>
            </div>
          </li>
        </ul>
        <p class="muted">Nếu trùng ngày, mục nằm trên được ưu tiên.</p>
      </div>
    </div>
  </div>
</template>

<style scoped>
.seasons { display: grid; gap: 0.85rem; }
.seasons__list { list-style: none; margin: 0; padding: 0; }
.seasons__list li { border-bottom: 1px dashed var(--line); padding: 0.7rem 0; }
.seasons__list li:first-child { padding-top: 0; }
.seasons__row { display: flex; align-items: center; gap: 0.85rem; }
.seasons__row label { flex: 1; min-width: 0; display: grid; cursor: pointer; }
.seasons__row label .muted { font-size: 0.88rem; }
.seasons__row .p-button { flex-shrink: 0; }
.seasons__icon { font-size: 1.4rem; color: var(--accent); flex-shrink: 0; }
.is-off .seasons__icon, .is-off .seasons__row label { opacity: 0.55; }
.seasons__body { margin: 0.85rem 0 0.35rem; }
.seasons__date { display: flex; gap: 0.5rem; }
.seasons__date > :last-child { flex: 1; }
.seasons__foot { display: flex; align-items: center; gap: 1rem; }
.seasons__foot a { display: inline-flex; align-items: center; gap: 0.35rem; }
</style>
