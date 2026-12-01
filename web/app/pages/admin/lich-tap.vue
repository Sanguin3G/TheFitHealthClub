<script setup lang="ts">
import type { AdminClassType, AdminCoach, AdminException, AdminSlot, AdminSpecialHours } from '~/types/admin'
import { emptyText } from '~/types/admin'
import type { Day } from '~/types/site'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const types = useCrud<AdminClassType>('class-types')
const slots = useCrud<AdminSlot>('class-slots')
const exceptions = useCrud<AdminException>('class-exceptions')
const special = useCrud<AdminSpecialHours>('special-hours')
const coaches = useCrud<AdminCoach>('coaches')
onMounted(() => Promise.all([types.load(), slots.load(), exceptions.load(), special.load(), coaches.load()]))

const days: { value: Day, label: string }[] = [
  { value: 'Monday', label: 'Thứ 2' }, { value: 'Tuesday', label: 'Thứ 3' }, { value: 'Wednesday', label: 'Thứ 4' },
  { value: 'Thursday', label: 'Thứ 5' }, { value: 'Friday', label: 'Thứ 6' }, { value: 'Saturday', label: 'Thứ 7' }, { value: 'Sunday', label: 'Chủ nhật' },
]
const dayLabel = (d: Day) => days.find(x => x.value === d)?.label ?? d
const typeName = (id: number) => types.items.value.find(t => t.id === id)?.name.vi ?? '—'
const coachName = (id: number | null) => coaches.items.value.find(c => c.id === id)?.name ?? '—'
const hhmm = (t: string | null) => t?.slice(0, 5) ?? ''
const toTime = (v: string | null | undefined) => (v ? `${v.slice(0, 5)}:00` : null)
const slotsOn = (d: Day) => slots.items.value.filter(s => s.day === d).sort((a, b) => a.startTime.localeCompare(b.startTime))
const slotLabel = (s: AdminSlot) => `${dayLabel(s.day)} ${hhmm(s.startTime)} · ${typeName(s.classTypeId)}`
const coachOptions = computed(() => [{ id: null as number | null, name: '— Chưa phân công —' }, ...coaches.items.value.map(c => ({ id: c.id as number | null, name: c.name }))])
const today = new Date().toISOString().slice(0, 10)
const fmtDate = (iso: string) => iso.split('-').reverse().join('/')

// ── Class type dialog ──
const type = ref<AdminClassType | null>(null)
const openType = (t?: AdminClassType) => {
  type.value = t ? JSON.parse(JSON.stringify(t)) : { id: 0, name: emptyText(), description: emptyText(), defaultCapacity: 4, defaultDurationMinutes: 60, sortOrder: types.items.value.length + 1, isVisible: true, needsConfirmation: false }
}
async function saveType() { if (type.value) { await types.save(type.value); type.value = null } }

// ── Weekly slot dialog ──
const slot = ref<AdminSlot | null>(null)
const openSlot = (s?: AdminSlot, day: Day = 'Monday') => {
  const first = types.items.value[0]
  slot.value = s
    ? JSON.parse(JSON.stringify(s))
    : { id: 0, classTypeId: first?.id ?? 0, coachId: null, day, startTime: '07:00:00', durationMinutes: first?.defaultDurationMinutes ?? 60, capacity: first?.defaultCapacity ?? 4, validFrom: null, validUntil: null, sortOrder: 0, isVisible: true, needsConfirmation: false }
}
async function saveSlot() {
  if (!slot.value) return
  await slots.save({ ...slot.value, startTime: toTime(slot.value.startTime)!, validFrom: slot.value.validFrom || null, validUntil: slot.value.validUntil || null })
  slot.value = null
}

// ── One-off change dialog ──
const ex = ref<AdminException | null>(null)
const openException = (e?: AdminException) => {
  ex.value = e ? JSON.parse(JSON.stringify(e)) : { id: 0, classSlotId: slots.items.value[0]?.id ?? 0, date: today, kind: 'Cancelled', newStartTime: null, newCoachId: null, note: emptyText() }
  ex.value!.note ??= emptyText()
}
async function saveException() {
  if (!ex.value) return
  const e = ex.value
  await exceptions.save({ ...e, newStartTime: e.kind === 'Changed' ? toTime(e.newStartTime) : null, newCoachId: e.kind === 'Changed' ? e.newCoachId : null, note: e.note?.vi?.trim() ? e.note : null })
  ex.value = null
}

// ── Special day dialog ──
const sd = ref<AdminSpecialHours | null>(null)
const openSpecial = (s?: AdminSpecialHours) => {
  sd.value = s ? JSON.parse(JSON.stringify(s)) : { id: 0, date: today, isClosed: true, opens: null, closes: null, note: emptyText() }
}
async function saveSpecial() {
  if (!sd.value) return
  await special.save({ ...sd.value, opens: sd.value.isClosed ? null : toTime(sd.value.opens), closes: sd.value.isClosed ? null : toTime(sd.value.closes) })
  sd.value = null
}
const upcoming = <T extends { date: string }>(list: T[]) => list.filter(x => x.date >= today).sort((a, b) => a.date.localeCompare(b.date))
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Lịch tập</h1>
        <p class="muted">Lớp lặp lại hằng tuần, thay đổi cho một buổi cụ thể, và ngày nghỉ / giờ đặc biệt. Ngày nghỉ tự huỷ các lớp trong ngày đó.</p>
      </div>
      <div class="page__actions">
        <a href="/lich-tap" target="_blank" class="p-button p-button-secondary p-button-outlined preview-link"><Icon name="ph:arrow-square-out" /> Xem lịch trên trang</a>
      </div>
    </header>

    <!-- Weekly timetable -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:calendar-dots-duotone" /> Lịch hằng tuần</h2>
        <PButton label="Thêm lớp" :disabled="!types.items.value.length" @click="openSlot()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <p v-if="!types.items.value.length" class="muted">Tạo ít nhất một loại lớp bên dưới trước.</p>
      <div class="week">
        <div v-for="d in days" :key="d.value" class="week__day">
          <h3>{{ d.label }}</h3>
          <button v-for="s in slotsOn(d.value)" :key="s.id" type="button" class="slot" :class="{ 'slot--off': !s.isVisible }" @click="openSlot(s)">
            <strong>{{ hhmm(s.startTime) }}</strong> {{ typeName(s.classTypeId) }}
            <span class="muted">{{ coachName(s.coachId) }} · {{ s.capacity }} người</span>
            <span v-if="s.needsConfirmation" class="chip chip--warn">Cần xác nhận</span>
          </button>
          <button type="button" class="slot slot--add" :disabled="!types.items.value.length" @click="openSlot(undefined, d.value)"><Icon name="ph:plus" /> Thêm</button>
        </div>
      </div>
    </section>

    <!-- One-off changes -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:arrows-clockwise-duotone" /> Thay đổi cho một buổi</h2>
        <PButton label="Huỷ / đổi một buổi" severity="secondary" outlined :disabled="!slots.items.value.length" @click="openException()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <p v-if="!upcoming(exceptions.items.value).length" class="muted">Không có thay đổi sắp tới.</p>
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
                <PButton severity="danger" text aria-label="Xoá" @click="exceptions.remove(e, fmtDate(e.date))"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- Special days -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:calendar-x-duotone" /> Ngày nghỉ & giờ đặc biệt</h2>
        <PButton label="Thêm ngày" severity="secondary" outlined @click="openSpecial()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <p v-if="!upcoming(special.items.value).length" class="muted">Không có ngày đặc biệt sắp tới. Thêm lịch nghỉ Tết, nghỉ lễ… ở đây.</p>
      <table v-else class="list">
        <tbody>
          <tr v-for="s in upcoming(special.items.value)" :key="s.id">
            <td>
              <strong>{{ fmtDate(s.date) }}</strong> {{ s.isClosed ? 'Nghỉ' : `${hhmm(s.opens)}–${hhmm(s.closes)}` }}
              <span class="muted">{{ s.note.vi }}</span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton label="Sửa" severity="secondary" text @click="openSpecial(s)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xoá" @click="special.remove(s, fmtDate(s.date))"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- Class types -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:person-simple-tai-chi-duotone" /> Loại lớp</h2>
        <PButton label="Thêm loại lớp" severity="secondary" outlined @click="openType()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <table class="list">
        <tbody>
          <tr v-for="(t, i) in types.items.value" :key="t.id">
            <td>
              <strong>{{ t.name.vi }}</strong>
              <span class="muted">{{ t.defaultDurationMinutes }} phút · tối đa {{ t.defaultCapacity }} người</span>
              <span v-if="!t.isVisible" class="chip chip--off">Đang ẩn</span>
              <span v-if="t.needsConfirmation" class="chip chip--warn">Cần xác nhận</span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="types.move(types.items.value, t, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === types.items.value.length - 1" aria-label="Xuống" @click="types.move(types.items.value, t, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="openType(t)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xoá" @click="types.remove(t, `${t.name.vi} (và mọi lớp hằng tuần của loại này)`)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- Dialogs -->
    <PDialog :visible="!!slot" modal :header="slot?.id ? 'Sửa lớp hằng tuần' : 'Thêm lớp hằng tuần'" :style="{ width: 'min(40rem, 96vw)' }" @update:visible="v => { if (!v) slot = null }">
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
        <div class="flag-row">
          <label><PToggleSwitch v-model="slot.isVisible" /> Hiện trên lịch</label>
          <label><PCheckbox v-model="slot.needsConfirmation" binary /> Cần xác nhận</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="slot = null" />
          <PButton v-if="slot.id" label="Xoá lớp này" severity="danger" text class="push-right" @click="slots.remove(slot, slotLabel(slot)).then(ok => { if (ok) slot = null })" />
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
        <LocalizedField v-model="ex.note" label="Lý do (hiện cho khách)" hint="Ví dụ: HLV bận việc, bảo trì máy." />
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="ex = null" />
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

    <PDialog :visible="!!type" modal :header="type?.id ? 'Sửa loại lớp' : 'Thêm loại lớp'" :style="{ width: 'min(38rem, 96vw)' }" @update:visible="v => { if (!v) type = null }">
      <form v-if="type" class="form-grid" @submit.prevent="saveType">
        <LocalizedField v-model="type.name" label="Tên lớp" required hint="Ví dụ: Mat Pilates, Reformer cơ bản" />
        <LocalizedField v-model="type.description" label="Mô tả ngắn" multiline :rows="2" />
        <div class="form-grid form-grid--2">
          <AdminField label="Thời lượng mặc định (phút)"><PInputNumber v-model="type.defaultDurationMinutes" :min="10" :max="300" :step="5" fluid /></AdminField>
          <AdminField label="Số người tối đa mặc định"><PInputNumber v-model="type.defaultCapacity" :min="1" :max="50" fluid /></AdminField>
        </div>
        <div class="flag-row">
          <label><PToggleSwitch v-model="type.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="type.needsConfirmation" binary /> Cần xác nhận</label>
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
.week { display: grid; gap: 0.5rem; }
@media (min-width: 1100px) { .week { grid-template-columns: repeat(7, minmax(0, 1fr)); } }
.week__day { display: grid; gap: 0.4rem; align-content: start; padding: 0.5rem; border: 1px solid var(--line); border-radius: 6px; background: var(--bg); }
.week__day h3 { font-size: 0.85rem; padding-bottom: 0.3rem; border-bottom: 1px solid var(--line); }
.slot {
  display: grid; gap: 0.1rem; text-align: left; font: inherit; font-size: 0.85rem; color: var(--text); cursor: pointer;
  padding: 0.4rem 0.5rem; border-radius: 4px; border: 1px solid var(--line); border-left: 3px solid var(--accent); background: var(--surface);
}
.slot:hover { border-color: var(--accent); }
.slot .muted { font-size: 0.78rem; }
.slot--off { opacity: 0.55; }
.slot--add { border-style: dashed; border-left-width: 1px; color: var(--muted); display: flex; align-items: center; gap: 0.3rem; justify-content: center; }
.slot--add:disabled { cursor: not-allowed; }
.preview-link { display: inline-flex; align-items: center; gap: 0.4rem; text-decoration: none; }
.push-right { margin-left: auto; }
</style>
