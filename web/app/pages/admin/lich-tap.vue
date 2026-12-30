<script setup lang="ts">
import FullCalendar from '@fullcalendar/vue3'
import timeGridPlugin from '@fullcalendar/timegrid'
import interactionPlugin from '@fullcalendar/interaction'
import viLocale from '@fullcalendar/core/locales/vi'
import type { CalendarOptions, DateSelectArg, DatesSetArg, EventClickArg, EventDropArg, EventInput } from '@fullcalendar/core'
import type { EventResizeDoneArg } from '@fullcalendar/interaction'
import { useToast } from 'primevue/usetoast'
import type { AdminClassType, AdminCoach, AdminException, AdminSettings, AdminSlot, AdminSpecialHours } from '~/types/admin'
import { emptyText } from '~/types/admin'
import type { Day, ScheduleWeek } from '~/types/site'

// Schedule editor on a real calendar.
// "Lịch mẫu hằng tuần": the repeating timetable. Drag to move, drag the bottom edge to change length,
//   drag across an empty area to add a class, click a class to edit it.
// "Theo ngày": the actual weeks, with one-off changes and holidays. Click a class to cancel or change just that day.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const toast = useToast()
const types = useCrud<AdminClassType>('class-types')
const slots = useCrud<AdminSlot>('class-slots')
const exceptions = useCrud<AdminException>('class-exceptions')
const special = useCrud<AdminSpecialHours>('special-hours')
const coaches = useCrud<AdminCoach>('coaches')
const settings = ref<AdminSettings>()
onMounted(async () => {
  await Promise.all([types.load(), slots.load(), exceptions.load(), special.load(), coaches.load()])
  settings.value = await api.get<AdminSettings>('settings')
})

const days: { value: Day, label: string }[] = [
  { value: 'Monday', label: 'Thứ 2' }, { value: 'Tuesday', label: 'Thứ 3' }, { value: 'Wednesday', label: 'Thứ 4' },
  { value: 'Thursday', label: 'Thứ 5' }, { value: 'Friday', label: 'Thứ 6' }, { value: 'Saturday', label: 'Thứ 7' }, { value: 'Sunday', label: 'Chủ nhật' },
]
const JS_DAYS: Day[] = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday']
const dayLabel = (d: Day) => days.find(x => x.value === d)?.label ?? d
const typeOf = (id: number) => types.items.value.find(t => t.id === id)
const coachName = (id: number | null) => coaches.items.value.find(c => c.id === id)?.name ?? ''
const hhmm = (t: string | null | undefined) => t?.slice(0, 5) ?? ''
const toTime = (v: string | null | undefined) => (v ? `${v.slice(0, 5)}:00` : null)
const fmtDate = (iso: string) => iso.split('-').reverse().join('/')
const today = vnToday()
const coachOptions = computed(() => [{ id: null as number | null, name: '— Chưa phân công —' }, ...coaches.items.value.map(c => ({ id: c.id as number | null, name: c.name }))])
const slotLabel = (s: AdminSlot) => `${dayLabel(s.day)} ${hhmm(s.startTime)} · ${typeOf(s.classTypeId)?.name.vi ?? '—'}`

// ── Calendar helpers ──
const mode = ref<'template' | 'dated'>('template')
const TEMPLATE_MONDAY = '2024-01-01' // any Monday: the weekly template is drawn on this fixed week
const localDate = (d: Date) => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
const localTime = (d: Date) => `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}:00`
const minutesBetween = (a: Date, b: Date) => Math.round((b.getTime() - a.getTime()) / 60000)
const plusMinutes = (iso: string, time: string, minutes: number) => {
  const d = new Date(`${iso}T${time}`)
  d.setMinutes(d.getMinutes() + minutes)
  return `${localDate(d)}T${localTime(d)}`
}

// Visible hours follow the opening hours (a little padding), so the grid isn't mostly empty night.
const visibleHours = computed(() => {
  const open = settings.value?.openingHours.filter(h => h.opens && h.closes) ?? []
  const starts = [...open.map(h => h.opens!), ...slots.items.value.map(s => s.startTime)].sort()
  const ends = [...open.map(h => h.closes!)].sort()
  return { min: starts[0]?.slice(0, 2) ? `${starts[0].slice(0, 2)}:00:00` : '06:00:00', max: ends.at(-1) ?? '22:00:00' }
})

// Soft fill in the class colour with a solid left edge; text stays the page's own colour.
const tint = (color = '#a8743a') => ({
  backgroundColor: `color-mix(in srgb, ${color} 20%, var(--surface))`,
  borderColor: color,
  textColor: 'var(--text)',
})

// Opening hours shade the closed part of each day.
const businessHours = computed(() => (settings.value?.openingHours ?? [])
  .filter(h => h.opens && h.closes)
  .map(h => ({ daysOfWeek: [JS_DAYS.indexOf(h.day)], startTime: h.opens!.slice(0, 5), endTime: h.closes!.slice(0, 5) })))

const templateEvents = computed<EventInput[]>(() => slots.items.value.map((s) => {
  const date = addDays(TEMPLATE_MONDAY, days.findIndex(d => d.value === s.day))
  const type = typeOf(s.classTypeId)
  return {
    id: String(s.id), start: `${date}T${s.startTime}`, end: plusMinutes(date, s.startTime, s.durationMinutes),
    title: type?.name.vi ?? 'Lớp', ...tint(type?.color),
    classNames: [!s.isVisible ? 'ev--hidden' : ''],
    extendedProps: { coach: coachName(s.coachId), capacity: s.capacity, needsCheck: s.needsConfirmation },
  }
}))

const week = ref<ScheduleWeek>()
async function loadWeek(from: string) {
  week.value = await $fetch<ScheduleWeek>(`/api/public/schedule?from=${from}&days=7`)
}
const datedEvents = computed<EventInput[]>(() => {
  const w = week.value
  if (!w) return []
  const classes = w.classes.map((c) => {
    const type = typeOf(c.classTypeId)
    return {
      id: `${c.slotId}|${c.date}`, start: `${c.date}T${c.start}`, end: `${c.date}T${c.end}`,
      title: type?.name.vi ?? 'Lớp', ...tint(type?.color),
      classNames: [c.status === 'Cancelled' ? 'ev--cancelled' : c.status === 'Changed' ? 'ev--changed' : ''],
      extendedProps: { coach: coachName(c.coachId), capacity: c.capacity, status: c.status, slotId: c.slotId, date: c.date },
    }
  })
  const closures = w.closures.map(c => ({ start: c.date, allDay: true, display: 'background', classNames: ['ev--closed'], title: c.note?.vi || 'Nghỉ' }))
  return [...classes, ...closures]
})

async function onDrop(info: EventDropArg | EventResizeDoneArg) {
  const start = info.event.start!
  const end = info.event.end!
  if (mode.value === 'template') {
    const slot = slots.items.value.find(s => String(s.id) === info.event.id)
    if (!slot) return info.revert()
    try {
      await slots.save({ ...slot, day: JS_DAYS[start.getDay()]!, startTime: localTime(start), durationMinutes: minutesBetween(start, end) })
    }
    catch { info.revert() }
    return
  }
  // Dated view: moving one class = a one-off time change for that day only.
  const { slotId, date } = info.event.extendedProps as { slotId: number, date: string }
  if (localDate(start) !== date) {
    info.revert()
    toast.add({ severity: 'info', summary: 'Chỉ đổi được giờ trong cùng ngày', detail: 'Muốn đổi sang thứ khác cho mọi tuần, hãy kéo lớp ở "Lịch mẫu hằng tuần".', life: 6000 })
    return
  }
  const existing = exceptions.items.value.find(e => e.classSlotId === slotId && e.date === date)
  try {
    await exceptions.save({ ...(existing ?? { id: 0, note: null, newCoachId: null }), classSlotId: slotId, date, kind: 'Changed', newStartTime: localTime(start) } as AdminException)
    await loadWeek(currentFrom.value)
  }
  catch { info.revert() }
}

function onSelect(sel: DateSelectArg) {
  sel.view.calendar.unselect()
  if (mode.value !== 'template') return
  openSlot(undefined, JS_DAYS[sel.start.getDay()]!, localTime(sel.start), minutesBetween(sel.start, sel.end))
}

function onClick(info: EventClickArg) {
  if (mode.value === 'template') {
    const slot = slots.items.value.find(s => String(s.id) === info.event.id)
    if (slot) openSlot(slot)
    return
  }
  const { slotId, date } = info.event.extendedProps as { slotId?: number, date?: string }
  if (!slotId || !date) return
  const existing = exceptions.items.value.find(e => e.classSlotId === slotId && e.date === date)
  openException(existing, slotId, date)
}

const currentFrom = ref(mondayOf(today))
function onDates(arg: DatesSetArg) {
  if (mode.value !== 'dated') return
  currentFrom.value = localDate(arg.start)
  loadWeek(currentFrom.value)
}

const options = computed<CalendarOptions>(() => ({
  plugins: [timeGridPlugin, interactionPlugin],
  initialView: 'timeGridWeek',
  initialDate: mode.value === 'template' ? TEMPLATE_MONDAY : currentFrom.value,
  locale: viLocale,
  firstDay: 1,
  allDaySlot: mode.value === 'dated',
  allDayText: 'Cả ngày',
  headerToolbar: mode.value === 'dated' ? { left: 'prev,next today', center: 'title', right: '' } : false,
  dayHeaderFormat: mode.value === 'template' ? { weekday: 'long' } : { weekday: 'short', day: 'numeric', month: 'numeric' },
  slotMinTime: visibleHours.value.min,
  slotMaxTime: visibleHours.value.max,
  slotDuration: '00:30:00',
  snapDuration: '00:15:00',
  slotLabelFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
  eventTimeFormat: { hour: '2-digit', minute: '2-digit', hour12: false },
  height: 'auto',
  businessHours: businessHours.value,
  nowIndicator: mode.value === 'dated',
  editable: true,
  eventDurationEditable: mode.value === 'template',
  selectable: mode.value === 'template',
  selectMirror: true,
  events: mode.value === 'template' ? templateEvents.value : datedEvents.value,
  eventDrop: onDrop,
  eventResize: onDrop,
  select: onSelect,
  eventClick: onClick,
  datesSet: onDates,
  // The weekly template has no real dates, so mark today's weekday the way the dated view marks today.
  dayHeaderClassNames: (arg: { date: Date }) => (mode.value === 'template' && arg.date.getDay() === new Date().getDay() ? ['is-weekday-today'] : []),
  dayCellClassNames: (arg: { date: Date }) => (mode.value === 'template' && arg.date.getDay() === new Date().getDay() ? ['is-weekday-today'] : []),
}))

// ── Class type dialog ──
const swatches = ['#a8743a', '#4f7a6a', '#7a5c8f', '#b0553f', '#3f6a8f', '#8a8a3a', '#5c5c5c']
const type = ref<AdminClassType | null>(null)
const openType = (t?: AdminClassType) => {
  type.value = t ? types.draft(t) : { id: 0, name: emptyText(), description: emptyText(), defaultCapacity: 4, defaultDurationMinutes: 60, color: swatches[types.items.value.length % swatches.length]!, sortOrder: types.items.value.length + 1, isVisible: true, needsConfirmation: false }
}
async function saveType() { if (type.value) { await types.save(type.value); type.value = null } }

// ── Weekly slot dialog (with "also add to other days") ──
const slot = ref<AdminSlot | null>(null)
const copyTo = ref<Day[]>([])
const openSlot = (s?: AdminSlot, day: Day = 'Monday', start = '07:00:00', duration?: number) => {
  const first = types.items.value[0]
  copyTo.value = []
  slot.value = s
    ? slots.draft(s)
    : { id: 0, classTypeId: first?.id ?? 0, coachId: null, day, startTime: start, durationMinutes: duration && duration >= 15 ? duration : (first?.defaultDurationMinutes ?? 60), capacity: first?.defaultCapacity ?? 4, validFrom: null, validUntil: null, sortOrder: 0, isVisible: true, needsConfirmation: false }
}
async function saveSlot() {
  if (!slot.value) return
  const base = { ...slot.value, startTime: toTime(slot.value.startTime)!, validFrom: slot.value.validFrom || null, validUntil: slot.value.validUntil || null }
  await slots.save(base)
  for (const d of copyTo.value.filter(d => d !== base.day)) await slots.save({ ...base, id: 0, day: d })
  if (copyTo.value.length) toast.add({ severity: 'success', summary: `Đã thêm vào ${copyTo.value.length} thứ khác`, life: 3000 })
  slot.value = null
}
watch(() => slot.value?.classTypeId, (id, old) => {
  // Picking another class type on a new slot takes that type's usual length and size.
  const t = id ? typeOf(id) : undefined
  if (slot.value && !slot.value.id && old !== undefined && t) {
    slot.value.durationMinutes = t.defaultDurationMinutes
    slot.value.capacity = t.defaultCapacity
  }
})

// ── One-off change dialog ──
const ex = ref<AdminException | null>(null)
const openException = (e?: AdminException, slotId?: number, date?: string) => {
  ex.value = e ? JSON.parse(JSON.stringify(e)) : { id: 0, classSlotId: slotId ?? slots.items.value[0]?.id ?? 0, date: date ?? today, kind: 'Cancelled', newStartTime: null, newCoachId: null, note: emptyText() }
  ex.value!.note ??= emptyText()
}
async function saveException() {
  if (!ex.value) return
  const e = ex.value
  await exceptions.save({ ...e, newStartTime: e.kind === 'Changed' ? toTime(e.newStartTime) : null, newCoachId: e.kind === 'Changed' ? e.newCoachId : null, note: e.note?.vi?.trim() ? e.note : null })
  ex.value = null
  if (mode.value === 'dated') loadWeek(currentFrom.value)
}
async function undoException(e: AdminException) {
  if (await exceptions.remove(e, `thay đổi ngày ${fmtDate(e.date)}`)) { ex.value = null; if (mode.value === 'dated') loadWeek(currentFrom.value) }
}

// ── Special days, with holiday presets ──
const sd = ref<AdminSpecialHours | null>(null)
const openSpecial = (s?: AdminSpecialHours) => {
  sd.value = s ? JSON.parse(JSON.stringify(s)) : { id: 0, date: today, isClosed: true, opens: null, closes: null, note: emptyText() }
}
async function saveSpecial() {
  if (!sd.value) return
  await special.save({ ...sd.value, opens: sd.value.isClosed ? null : toTime(sd.value.opens), closes: sd.value.isClosed ? null : toTime(sd.value.closes) })
  sd.value = null
  if (mode.value === 'dated') loadWeek(currentFrom.value)
}
// Public holidays for the coming year (Tết 2027: mùng 1 = 06/02/2027; state holiday 04–10/02). Tick the days the gym closes.
const presets = [
  { date: '2027-01-01', vi: 'Tết Dương lịch', en: 'New Year\'s Day', zh: '元旦' },
  { date: '2027-02-05', vi: 'Nghỉ Tết (29 Tết, giao thừa)', en: 'Tết Eve', zh: '越南春节除夕' },
  { date: '2027-02-06', vi: 'Nghỉ Tết (Mùng 1)', en: 'Tết holiday (day 1)', zh: '越南春节 初一' },
  { date: '2027-02-07', vi: 'Nghỉ Tết (Mùng 2)', en: 'Tết holiday (day 2)', zh: '越南春节 初二' },
  { date: '2027-02-08', vi: 'Nghỉ Tết (Mùng 3)', en: 'Tết holiday (day 3)', zh: '越南春节 初三' },
  { date: '2027-04-30', vi: 'Ngày Thống nhất 30/4', en: 'Reunification Day', zh: '南方解放日' },
  { date: '2027-05-01', vi: 'Quốc tế Lao động 1/5', en: 'Labour Day', zh: '劳动节' },
  { date: '2027-09-02', vi: 'Quốc khánh 2/9', en: 'National Day', zh: '国庆节' },
]
const presetOpen = ref(false)
const picked = ref<string[]>([])
const taken = (d: string) => special.items.value.some(s => s.date === d)
async function addPresets() {
  for (const p of presets.filter(p => picked.value.includes(p.date) && !taken(p.date))) {
    await special.save({ id: 0, date: p.date, isClosed: true, opens: null, closes: null, note: { vi: p.vi, en: p.en, zh: p.zh } })
  }
  presetOpen.value = false
  picked.value = []
}
const upcoming = <T extends { date: string }>(list: T[]) => list.filter(x => x.date >= today).sort((a, b) => a.date.localeCompare(b.date))

// ── Inspector ──
const inspector = useInspector()
watchEffect(() => {
  const s = slots.items.value
  inspector.value = {
    previewPath: '/lich-tap',
    previewLabel: 'trang Lịch tập',
    stats: [
      { label: 'Lớp đã có HLV', value: s.filter(x => x.coachId).length, total: s.length },
      { label: 'Lớp đã kiểm tra', value: s.filter(x => !x.needsConfirmation).length, total: s.length },
    ],
    selected: null,
    tips: [
      'Kéo một lớp để đổi thứ hoặc giờ; kéo mép dưới để đổi thời lượng.',
      'Kéo chuột qua vùng trống để thêm lớp vào đúng giờ đó.',
      'Chỉ nghỉ một buổi? Chuyển sang "Theo ngày" rồi bấm vào lớp đó.',
      'Ngày nghỉ lễ tự huỷ mọi lớp trong ngày.',
    ],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Lịch tập</h1>
        <p class="muted">Lịch lớp nhóm hiện ở trang Lịch tập. Màu của mỗi lớp đặt ở mục Loại lớp bên dưới.</p>
      </div>
      <div class="page__actions">
        <PButton label="Thêm lớp" :disabled="!types.items.value.length" @click="openSlot()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
    </header>

    <section class="panel cal">
      <div class="tabbar" role="tablist">
        <button type="button" role="tab" :aria-selected="mode === 'template'" @click="mode = 'template'"><Icon name="ph:repeat-duotone" /> Lịch mẫu hằng tuần</button>
        <button type="button" role="tab" :aria-selected="mode === 'dated'" @click="mode = 'dated'"><Icon name="ph:calendar-dots-duotone" /> Theo ngày (nghỉ, đổi giờ)</button>
      </div>
      <p class="muted cal__hint">
        <template v-if="mode === 'template'">Lặp lại mỗi tuần. Kéo để đổi giờ, kéo mép dưới để đổi thời lượng, kéo qua vùng trống để thêm lớp.</template>
        <template v-else>Các tuần thật. Bấm một lớp để huỷ hoặc đổi riêng buổi đó; kéo lên xuống để đổi giờ trong ngày.</template>
      </p>
      <div class="legend">
        <span v-for="t in types.items.value" :key="t.id"><i :style="{ background: t.color }" /> {{ t.name.vi }}</span>
        <span v-if="mode === 'template'"><i class="legend__hidden" /> Đang ẩn</span>
        <span v-else><i class="legend__cancel" /> Đã huỷ</span>
        <span v-if="mode === 'template'"><Icon name="ph:seal-question-fill" class="legend__check" /> Cần kiểm tra</span>
        <span><i class="legend__closed" /> Ngoài giờ mở cửa</span>
      </div>
      <ClientOnly>
        <FullCalendar :key="mode" :options="options">
          <template #eventContent="{ event, timeText }">
            <div class="ev" :title="`${timeText} · ${event.title}${event.extendedProps.coach ? ` · ${event.extendedProps.coach}` : ''}`">
              <span class="ev__line ev__sub">
                {{ timeText }}
                <Icon v-if="event.extendedProps.needsCheck" name="ph:seal-question-fill" class="ev__check" title="Cần kiểm tra" />
              </span>
              <strong class="ev__name">{{ event.title }}</strong>
              <span class="ev__line ev__sub">{{ event.extendedProps.status === 'Cancelled' ? 'Huỷ buổi này' : event.extendedProps.coach }}</span>
            </div>
          </template>
        </FullCalendar>
      </ClientOnly>
    </section>

    <div class="pair">
    <!-- Special days -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:calendar-x-duotone" /> Ngày nghỉ & giờ đặc biệt</h2>
        <div class="row-actions">
          <PButton label="Thêm ngày lễ" severity="secondary" outlined size="small" @click="presetOpen = true"><template #icon><Icon name="ph:confetti-duotone" /></template></PButton>
          <PButton label="Thêm ngày" severity="secondary" outlined size="small" @click="openSpecial()"><template #icon><Icon name="ph:plus" /></template></PButton>
        </div>
      </div>
      <AdminEmpty v-if="!upcoming(special.items.value).length" icon="ph:calendar-check-duotone" title="Không có ngày nghỉ sắp tới" text="Bấm &quot;Thêm ngày lễ&quot; để chọn nhanh Tết, 30/4, 2/9…" />
      <table v-else class="list">
        <tbody>
          <tr v-for="s in upcoming(special.items.value)" :key="s.id">
            <td><strong>{{ fmtDate(s.date) }}</strong> {{ s.isClosed ? 'Nghỉ' : `${hhmm(s.opens)}–${hhmm(s.closes)}` }} <span class="muted">{{ s.note.vi }}</span></td>
            <td class="num">
              <div class="row-actions">
                <PButton label="Sửa" severity="secondary" text @click="openSpecial(s)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xóa" @click="special.remove(s, fmtDate(s.date))"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- One-off changes -->
    <section class="panel">
      <h2><Icon name="ph:arrows-clockwise-duotone" /> Thay đổi riêng từng buổi</h2>
      <AdminEmpty v-if="!upcoming(exceptions.items.value).length" icon="ph:swap-duotone" title="Không có buổi nào bị huỷ hay đổi" text="Chuyển lịch sang &quot;Theo ngày&quot; rồi bấm vào một lớp để huỷ hoặc đổi riêng buổi đó." />
      <table v-else class="list">
        <tbody>
          <tr v-for="e in upcoming(exceptions.items.value)" :key="e.id">
            <td>
              <strong>{{ fmtDate(e.date) }}</strong>
              {{ slots.items.value.find(s => s.id === e.classSlotId) ? slotLabel(slots.items.value.find(s => s.id === e.classSlotId)!) : '—' }}
              <span class="chip" :class="{ 'chip--warn': e.kind === 'Cancelled' }">{{ e.kind === 'Cancelled' ? 'Huỷ lớp' : `Đổi sang ${hhmm(e.newStartTime) || 'giờ cũ'}${e.newCoachId ? ` · ${coachName(e.newCoachId)}` : ''}` }}</span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton label="Sửa" severity="secondary" text @click="openException(e)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Bỏ thay đổi" @click="undoException(e)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    </div>

    <!-- Class types -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:person-simple-tai-chi-duotone" /> Loại lớp</h2>
        <PButton label="Thêm loại lớp" severity="secondary" outlined size="small" @click="openType()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <table class="list">
        <tbody>
          <tr v-for="(t, i) in types.items.value" :key="t.id">
            <td>
              <i class="swatch" :style="{ background: t.color }" />
              <strong>{{ t.name.vi }}</strong>
              <span class="muted">{{ t.defaultDurationMinutes }} phút · tối đa {{ t.defaultCapacity }} người</span>
              <span v-if="!t.isVisible" class="chip chip--off">Đang ẩn</span>
              <ConfirmChip v-if="t.needsConfirmation" @confirm="types.confirm(t)" />
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="types.move(types.items.value, t, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === types.items.value.length - 1" aria-label="Xuống" @click="types.move(types.items.value, t, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="openType(t)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xóa" @click="types.remove(t, `${t.name.vi} (và mọi lớp hằng tuần của loại này)`)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- Dialogs -->
    <PDialog :visible="!!slot" modal :header="slot?.id ? 'Sửa lớp hằng tuần' : 'Thêm lớp hằng tuần'" :style="{ width: 'min(42rem, 96vw)' }" @update:visible="v => { if (!v) slot = null }">
      <form v-if="slot" class="form-grid" @submit.prevent="saveSlot">
        <div class="form-grid form-grid--2">
          <AdminField label="Loại lớp" required><PSelect v-model="slot.classTypeId" :options="types.items.value" :option-label="(t: AdminClassType) => t.name.vi" option-value="id" fluid /></AdminField>
          <AdminField label="Huấn luyện viên"><PSelect v-model="slot.coachId" :options="coachOptions" option-label="name" option-value="id" fluid /></AdminField>
          <AdminField label="Thứ" required><PSelect v-model="slot.day" :options="days" option-label="label" option-value="value" fluid /></AdminField>
          <AdminField label="Giờ bắt đầu" required><PInputText type="time" :model-value="hhmm(slot.startTime)" fluid @update:model-value="slot.startTime = $event ?? ''" /></AdminField>
          <AdminField label="Thời lượng (phút)"><PInputNumber v-model="slot.durationMinutes" :min="10" :max="300" :step="5" fluid /></AdminField>
          <AdminField label="Số người tối đa"><PInputNumber v-model="slot.capacity" :min="1" :max="50" fluid /></AdminField>
          <AdminField label="Bắt đầu áp dụng từ" hint="Để trống: áp dụng ngay."><PInputText v-model="slot.validFrom" type="date" fluid /></AdminField>
          <AdminField label="Áp dụng đến hết" hint="Để trống: không thời hạn."><PInputText v-model="slot.validUntil" type="date" fluid /></AdminField>
        </div>
        <AdminField label="Cũng thêm lớp giống hệt vào các thứ" hint="Tiện khi lớp diễn ra nhiều ngày trong tuần cùng một giờ.">
          <PMultiSelect v-model="copyTo" :options="days.filter(d => d.value !== slot!.day)" option-label="label" option-value="value" display="chip" placeholder="Không" fluid />
        </AdminField>
        <div class="flag-row">
          <label><PToggleSwitch v-model="slot.isVisible" /> Hiện trên lịch</label>
          <label><PCheckbox v-model="slot.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="slot = null" />
          <PButton v-if="slot.id" label="Xóa lớp này" severity="danger" text class="push-right" @click="slots.remove(slot, slotLabel(slot)).then(ok => { if (ok) slot = null })" />
        </div>
      </form>
    </PDialog>

    <PDialog :visible="!!ex" modal header="Huỷ hoặc đổi một buổi" :style="{ width: 'min(38rem, 96vw)' }" @update:visible="v => { if (!v) ex = null }">
      <form v-if="ex" class="form-grid" @submit.prevent="saveException">
        <AdminField label="Lớp" required><PSelect v-model="ex.classSlotId" :options="slots.items.value" :option-label="slotLabel" option-value="id" fluid /></AdminField>
        <AdminField label="Ngày" required hint="Phải đúng thứ của lớp đã chọn."><PInputText v-model="ex.date" type="date" fluid /></AdminField>
        <div class="flag-row">
          <label><PRadioButton v-model="ex.kind" value="Cancelled" /> Huỷ buổi này</label>
          <label><PRadioButton v-model="ex.kind" value="Changed" /> Đổi giờ / đổi HLV</label>
        </div>
        <div v-if="ex.kind === 'Changed'" class="form-grid form-grid--2">
          <AdminField label="Giờ mới" hint="Để trống: giữ giờ cũ."><PInputText type="time" :model-value="hhmm(ex.newStartTime)" fluid @update:model-value="ex.newStartTime = $event || null" /></AdminField>
          <AdminField label="HLV thay thế"><PSelect v-model="ex.newCoachId" :options="coachOptions" option-label="name" option-value="id" fluid /></AdminField>
        </div>
        <LocalizedField v-model="ex.note!" label="Lý do (hiện cho khách)" hint="Ví dụ: HLV bận việc, bảo trì máy." />
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Đóng" severity="secondary" outlined @click="ex = null" />
          <PButton v-if="ex.id" label="Bỏ thay đổi, học như thường" severity="secondary" text class="push-right" @click="undoException(ex)" />
        </div>
      </form>
    </PDialog>

    <PDialog :visible="!!sd" modal header="Ngày nghỉ / giờ đặc biệt" :style="{ width: 'min(38rem, 96vw)' }" @update:visible="v => { if (!v) sd = null }">
      <form v-if="sd" class="form-grid" @submit.prevent="saveSpecial">
        <AdminField label="Ngày" required><PInputText v-model="sd.date" type="date" fluid /></AdminField>
        <div class="flag-row">
          <label><PRadioButton v-model="sd.isClosed" :value="true" /> Nghỉ cả ngày (huỷ mọi lớp)</label>
          <label><PRadioButton v-model="sd.isClosed" :value="false" /> Mở cửa giờ khác</label>
        </div>
        <div v-if="!sd.isClosed" class="form-grid form-grid--2">
          <AdminField label="Mở cửa"><PInputText type="time" :model-value="hhmm(sd.opens)" fluid @update:model-value="sd.opens = $event || null" /></AdminField>
          <AdminField label="Đóng cửa"><PInputText type="time" :model-value="hhmm(sd.closes)" fluid @update:model-value="sd.closes = $event || null" /></AdminField>
        </div>
        <LocalizedField v-model="sd.note" label="Ghi chú (hiện cho khách)" hint="Ví dụ: Nghỉ Tết Nguyên đán." />
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="sd = null" />
        </div>
      </form>
    </PDialog>

    <PDialog v-model:visible="presetOpen" modal header="Thêm ngày lễ năm 2027" :style="{ width: 'min(34rem, 96vw)' }">
      <div class="form-grid">
        <p class="muted">Đánh dấu những ngày phòng tập nghỉ. Nhà nước cho nghỉ Tết 04/02–10/02/2027 (mùng 1 là 06/02); bạn chọn ngày nghỉ của phòng tập. Mọi lớp trong ngày nghỉ tự huỷ.</p>
        <label v-for="p in presets" :key="p.date" class="preset" :class="{ 'is-taken': taken(p.date) }">
          <PCheckbox v-model="picked" :value="p.date" :disabled="taken(p.date)" />
          <strong>{{ fmtDate(p.date) }}</strong> {{ p.vi }}
          <span v-if="taken(p.date)" class="chip">Đã có</span>
        </label>
        <div class="page__actions">
          <PButton :label="`Thêm ${picked.length} ngày`" :disabled="!picked.length" @click="addPresets" />
          <PButton label="Huỷ" severity="secondary" outlined @click="presetOpen = false" />
        </div>
      </div>
    </PDialog>

    <PDialog :visible="!!type" modal :header="type?.id ? 'Sửa loại lớp' : 'Thêm loại lớp'" :style="{ width: 'min(38rem, 96vw)' }" @update:visible="v => { if (!v) type = null }">
      <form v-if="type" class="form-grid" @submit.prevent="saveType">
        <LocalizedField v-model="type.name" label="Tên lớp" required hint="Ví dụ: Mat Pilates, Reformer cơ bản" />
        <LocalizedField v-model="type.description" label="Mô tả ngắn" multiline :rows="2" />
        <div class="form-grid form-grid--2">
          <AdminField label="Thời lượng mặc định (phút)"><PInputNumber v-model="type.defaultDurationMinutes" :min="10" :max="300" :step="5" fluid /></AdminField>
          <AdminField label="Số người tối đa mặc định"><PInputNumber v-model="type.defaultCapacity" :min="1" :max="50" fluid /></AdminField>
        </div>
        <AdminField label="Màu trên lịch">
          <div class="colors">
            <button v-for="c in swatches" :key="c" type="button" class="colors__swatch" :class="{ 'is-on': type.color === c }" :style="{ background: c }" :aria-label="c" @click="type!.color = c" />
            <label class="colors__custom"><input v-model="type.color" type="color"> Màu khác</label>
          </div>
        </AdminField>
        <div class="flag-row">
          <label><PToggleSwitch v-model="type.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="type.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="type = null" />
        </div>
      </form>
    </PDialog>
  </div>
</template>

<style scoped>
.cal { gap: 0.75rem; }
.cal__hint { font-size: 0.88rem; }
.legend { display: flex; flex-wrap: wrap; gap: 0.4rem 1rem; font-size: 0.85rem; }
.legend span { display: inline-flex; align-items: center; gap: 0.35rem; }
.legend i, .swatch { display: inline-block; width: 0.8rem; height: 0.8rem; border-radius: 3px; }
.legend__hidden { background: repeating-linear-gradient(45deg, var(--line), var(--line) 3px, transparent 3px, transparent 6px); border: 1px solid var(--line); }
.legend__cancel { background: var(--bg-alt); border: 1px dashed var(--muted); }
.swatch { margin-right: 0.4rem; vertical-align: -0.1em; }
.ev { display: flex; flex-direction: column; line-height: 1.25; font-size: 0.78rem; overflow: hidden; padding: 3px 5px; height: 100%; }
.ev__name { font-size: 0.8rem; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.ev__line { display: flex; align-items: center; gap: 0.25rem; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.ev__line b { font-variant-numeric: tabular-nums; }
.ev__sub { color: var(--muted); font-size: 0.72rem; }
.ev__check, .legend__check { color: #b7791f; flex-shrink: 0; }
.legend__closed { background: repeating-linear-gradient(45deg, var(--line), var(--line) 2px, transparent 2px, transparent 5px); border: 1px solid var(--line); }
.pair { display: grid; gap: 1.5rem; align-items: start; }
@media (min-width: 1100px) { .pair { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.pair > .panel { margin: 0; }
.colors { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.colors__swatch { width: 1.8rem; height: 1.8rem; border-radius: 6px; border: 2px solid transparent; cursor: pointer; }
.colors__swatch.is-on { border-color: var(--text); box-shadow: 0 0 0 2px var(--surface) inset; }
.colors__custom { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.85rem; cursor: pointer; margin-left: 0.5rem; }
.colors__custom input { width: 1.8rem; height: 1.8rem; padding: 0; border: 1px solid var(--line); border-radius: 6px; background: none; }
.preset { display: flex; align-items: center; gap: 0.6rem; padding: 0.35rem 0; border-bottom: 1px dashed var(--line); cursor: pointer; }
.preset.is-taken { opacity: 0.6; }
.push-right { margin-left: auto; }

/* FullCalendar, dressed in the admin's colours. */
.cal :deep(.fc) {
  --fc-border-color: color-mix(in srgb, var(--line) 75%, transparent);
  --fc-today-bg-color: color-mix(in srgb, var(--accent) 6%, transparent);
  --fc-now-indicator-color: #c0392b;
  --fc-page-bg-color: var(--surface);
  --fc-non-business-color: color-mix(in srgb, var(--bg-alt) 70%, transparent);
  font-size: 0.85rem;
}
/* Compact rows: the whole open day fits on screen instead of a very tall grid. */
.cal :deep(.fc .fc-timegrid-slot) { height: 1.55rem; }
.cal :deep(.fc .fc-timegrid-slot-minor) { border-top-style: dotted; }
.cal :deep(.fc .fc-scrollgrid) { border-radius: 6px; overflow: hidden; }
.cal :deep(.fc .fc-button) { background: var(--surface); color: var(--text); border-color: var(--line); text-transform: none; box-shadow: none; }
.cal :deep(.fc .fc-button:hover), .cal :deep(.fc .fc-button-active) { background: var(--bg-alt) !important; color: var(--text) !important; }
.cal :deep(.fc .fc-toolbar-title) { font-size: 1.05rem; }
.cal :deep(.fc .fc-col-header-cell-cushion) { text-transform: capitalize; text-decoration: none; color: var(--text); padding: 0.4rem 0; }
.cal :deep(.fc th.fc-col-header-cell.fc-day-today), .cal :deep(.fc th.is-weekday-today) { box-shadow: inset 0 -3px 0 var(--accent); }
.cal :deep(.fc th.fc-col-header-cell.fc-day-today .fc-col-header-cell-cushion), .cal :deep(.fc th.is-weekday-today .fc-col-header-cell-cushion) { color: var(--accent); font-weight: 700; }
.cal :deep(.fc th.fc-col-header-cell.fc-day-sun:not(.fc-day-today) .fc-col-header-cell-cushion) { color: #b53a2d; font-weight: 700; }
html.dark .cal :deep(.fc th.fc-col-header-cell.fc-day-sun:not(.fc-day-today) .fc-col-header-cell-cushion) { color: #e87a6e; }
.cal :deep(.fc .fc-timegrid-now-indicator-line) { border-width: 2px 0 0; }
.cal :deep(.fc td.is-weekday-today) { background: color-mix(in srgb, var(--accent) 6%, transparent); }
.cal :deep(.fc th.is-weekday-today .fc-col-header-cell-cushion)::after { content: ' · hôm nay'; font-weight: 600; color: var(--accent); }
.cal :deep(.fc .fc-timegrid-slot-label-cushion) { color: var(--muted); }
.cal :deep(.fc-timegrid-event) { border-radius: 5px; cursor: pointer; border-width: 0 0 0 3px; box-shadow: 0 1px 2px rgb(0 0 0 / 0.12); }
.cal :deep(.fc-timegrid-event:hover) { filter: brightness(1.04); }
.cal :deep(.fc-event.ev--hidden) { opacity: 0.45; background-image: repeating-linear-gradient(45deg, rgb(255 255 255 / 0.25), rgb(255 255 255 / 0.25) 4px, transparent 4px, transparent 8px); }
.cal :deep(.fc-event.ev--cancelled) { opacity: 0.5; text-decoration: line-through; background: var(--bg-alt) !important; color: var(--muted) !important; border-style: dashed; }
.cal :deep(.fc-event.ev--changed) { outline: 2px solid #b7791f; outline-offset: -2px; }
.cal :deep(.fc-bg-event.ev--closed) { background: repeating-linear-gradient(45deg, rgb(192 57 43 / 0.12), rgb(192 57 43 / 0.12) 6px, transparent 6px, transparent 12px); opacity: 1; }
</style>
