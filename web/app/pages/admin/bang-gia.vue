<script setup lang="ts">
import type { AdminFaq, AdminGoal, AdminPlan, AdminService, AdminSettings } from '~/types/admin'
import { useToast } from 'primevue/usetoast'
import { emptyText } from '~/types/admin'
import type { LocalizedText } from '~/types/site'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const services = useCrud<AdminService>('services')
const plans = useCrud<AdminPlan>('plans')
const goals = useCrud<AdminGoal>('goals')
const faqs = useCrud<AdminFaq>('faqs')
const api = useAdminApi()
const toast = useToast()
const settings = ref<AdminSettings>()
onMounted(async () => {
  await Promise.all([services.load(), plans.load(), goals.load(), faqs.load()])
  const loaded = await api.get<AdminSettings>('settings')
  settings.value = { ...loaded, pricingNote: loaded.pricingNote ?? emptyText() }
})

const plansOf = (s: AdminService) => plans.items.value.filter(p => p.serviceId === s.id).sort((a, b) => a.sortOrder - b.sortOrder)
const vnd = new Intl.NumberFormat('vi-VN')
const money = (v: number | null) => (v == null ? 'Liên hệ' : `${vnd.format(v)}₫`)
const today = new Date().toISOString().slice(0, 10)
const promoActive = (p: AdminPlan) => p.promoPriceVnd != null && (!p.promoUntil || p.promoUntil >= today)

const icons = [
  { value: 'ph:barbell-duotone', label: 'Tạ' },
  { value: 'ph:person-simple-run-duotone', label: 'Chạy / PT' },
  { value: 'ph:person-simple-tai-chi-duotone', label: 'Pilates / Yoga' },
  { value: 'ph:flower-lotus-duotone', label: 'Thư giãn / giãn cơ' },
  { value: 'ph:heartbeat-duotone', label: 'Tim mạch' },
  { value: 'ph:users-three-duotone', label: 'Lớp nhóm' },
  { value: 'ph:baby-duotone', label: 'Trẻ em' },
  { value: 'ph:sparkle-duotone', label: 'Đặc biệt' },
]

// Service dialog
const service = ref<AdminService | null>(null)
const openService = (s?: AdminService) => {
  service.value = s
    ? services.draft(s)
    : {
        id: 0, name: emptyText(), description: emptyText(), icon: 'ph:barbell-duotone', sortOrder: services.items.value.length + 1, isVisible: true, needsConfirmation: false,
        audience: null, includes: [], firstSession: null, format: null, withCoach: false, intensity: null, forForeignVisitors: false,
      }
  const draft = service.value!
  draft.audience ??= emptyText()
  draft.firstSession ??= emptyText()
  draft.format ??= emptyText()
}
const blankToNull = (t: LocalizedText | null) => (t?.vi?.trim() ? t : null)
const intensities = [{ value: null, label: '— Không hiện —' }, { value: 1, label: 'Nhẹ nhàng' }, { value: 2, label: 'Vừa phải' }, { value: 3, label: 'Mạnh' }]
async function saveService() {
  if (!service.value) return
  const s = service.value
  await services.save({ ...s, audience: blankToNull(s.audience), firstSession: blankToNull(s.firstSession), format: blankToNull(s.format) })
  service.value = null
}
async function removeService(s: AdminService) {
  if (await services.remove(s, s.name.vi)) plans.items.value = plans.items.value.filter(p => p.serviceId !== s.id)
}

// Plan dialog
const plan = ref<AdminPlan | null>(null)
const openPlan = (s: AdminService, p?: AdminPlan) => {
  plan.value = p
    ? plans.draft(p)
    : {
        id: 0, serviceId: s.id, name: emptyText(), sessions: null, validityDays: 30, priceVnd: null, promoPriceVnd: null,
        promoUntil: null, isHighlighted: false, note: emptyText(), sortOrder: plansOf(s).length + 1, isVisible: true, needsConfirmation: false,
      }
  plan.value!.note ??= emptyText()
}
async function savePlan() {
  if (!plan.value) return
  const body = { ...plan.value, note: plan.value.note?.vi?.trim() ? plan.value.note : null }
  await plans.save(body)
  plan.value = null
}
// Inspector: how complete the price list is, and the clicked plan.
const inspector = useInspector()
const selectedPlanId = ref<number | null>(null)
watchEffect(() => {
  const all = plans.items.value
  const sel = all.find(p => p.id === selectedPlanId.value)
  const svc = sel && services.items.value.find(s => s.id === sel.serviceId)
  inspector.value = {
    previewPath: '/bang-gia',
    previewLabel: 'trang Bảng giá',
    stats: [
      { label: 'Gói đã có giá', value: all.filter(p => p.priceVnd != null).length, total: all.length },
      { label: 'Gói đã kiểm tra', value: all.filter(p => !p.needsConfirmation).length, total: all.length },
      ...translationStats([...services.items.value.flatMap(s => [s.name, s.description]), ...all.map(p => p.name)]),
    ],
    selected: sel
      ? {
          title: sel.name.vi, subtitle: svc?.name.vi,
          fields: [
            { label: 'Giá', value: money(sel.priceVnd) },
            { label: 'Khuyến mãi', value: promoActive(sel) ? `${money(sel.promoPriceVnd)}${sel.promoUntil ? ` đến ${sel.promoUntil.split('-').reverse().join('/')}` : ''}` : '' },
            { label: 'Số buổi', value: sel.sessions ? String(sel.sessions) : 'Không giới hạn' },
            { label: 'Thời hạn', value: sel.validityDays ? `${sel.validityDays} ngày` : '' },
          ],
          isVisible: sel.isVisible, needsConfirmation: sel.needsConfirmation,
          onToggleVisible: () => plans.save({ ...sel, isVisible: !sel.isVisible }),
          onToggleConfirm: () => plans.save({ ...sel, needsConfirmation: !sel.needsConfirmation }),
          onEdit: () => svc && openPlan(svc, sel),
        }
      : null,
    tips: ['Để trống giá thì trang hiện "Liên hệ" thay vì con số.', 'Giá khuyến mãi tự hết hạn, giá gốc hiện gạch ngang bên cạnh.', 'Chỉ nên đánh dấu "Phổ biến" một gói mỗi dịch vụ.'],
  }
})

// ── Goals ("Bạn muốn đạt điều gì?") ──
const goalIcons = [
  { value: 'ph:fire-duotone', label: 'Lửa (giảm mỡ)' }, { value: 'ph:barbell-duotone', label: 'Tạ (tăng cơ)' },
  { value: 'ph:person-simple-tai-chi-duotone', label: 'Tư thế' }, { value: 'ph:flower-lotus-duotone', label: 'Thư giãn' },
  { value: 'ph:plant-duotone', label: 'Mầm cây (mới bắt đầu)' }, { value: 'ph:heartbeat-duotone', label: 'Tim mạch' },
  { value: 'ph:baby-duotone', label: 'Sau sinh' }, { value: 'ph:target-duotone', label: 'Mục tiêu' },
]
const goal = ref<AdminGoal | null>(null)
const openGoal = (g?: AdminGoal) => {
  goal.value = g ? goals.draft(g) : { id: 0, name: emptyText(), icon: 'ph:target-duotone', advice: null, serviceIds: [], sortOrder: goals.items.value.length + 1, isVisible: true, needsConfirmation: false }
  goal.value!.advice ??= emptyText()
}
async function saveGoal() {
  if (!goal.value) return
  await goals.save({ ...goal.value, advice: blankToNull(goal.value.advice) })
  goal.value = null
}
const serviceName = (id: number) => services.items.value.find(s => s.id === id)?.name.vi ?? '—'

// ── FAQ ──
const faq = ref<AdminFaq | null>(null)
const openFaq = (f?: AdminFaq) => {
  faq.value = f ? faqs.draft(f) : { id: 0, question: emptyText(), answer: emptyText(), sortOrder: faqs.items.value.length + 1, isVisible: true, needsConfirmation: false }
}
async function saveFaq() {
  if (!faq.value) return
  await faqs.save(faq.value)
  faq.value = null
}

// ── Trial note (stored in the general settings) ──
const savingNote = ref(false)
async function saveNote() {
  if (!settings.value) return
  savingNote.value = true
  try {
    const saved = await api.put<AdminSettings>('settings', { ...settings.value, pricingNote: blankToNull(settings.value.pricingNote) })
    settings.value = { ...saved, pricingNote: saved.pricingNote ?? emptyText() }
    toast.add({ severity: 'success', summary: 'Đã lưu lời mời tập thử', life: 2500 })
  }
  finally { savingNote.value = false }
}

const perSession = computed(() => {
  const p = plan.value
  const price = p?.promoPriceVnd ?? p?.priceVnd
  return p && price && p.sessions && p.sessions > 1 ? money(Math.round(price / p.sessions / 1000) * 1000) : null
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Dịch vụ & bảng giá</h1>
        <p class="muted">Mỗi dịch vụ có các gói tập. Để trống giá thì trang hiện "Liên hệ". Giá khuyến mãi tự hết hạn sau ngày kết thúc.</p>
      </div>
      <div class="page__actions">
        <PButton label="Thêm dịch vụ" @click="openService()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
    </header>

    <section v-for="(s, i) in services.items.value" :key="s.id" class="panel">
      <div class="panel__head">
        <h2>
          <Icon :name="s.icon" /> {{ s.name.vi }}
          <span v-if="!s.isVisible" class="chip chip--off">Đang ẩn</span>
          <ConfirmChip v-if="s.needsConfirmation" @confirm="services.confirm(s)" />
        </h2>
        <div class="row-actions">
          <label class="flag-row vis-toggle" title="Bật/tắt hiển thị dịch vụ này trên trang web">
            <PToggleSwitch :model-value="s.isVisible" @update:model-value="(v: boolean) => services.save({ ...s, isVisible: v })" />
            <span>{{ s.isVisible ? 'Đang hiện' : 'Đang ẩn' }}</span>
          </label>
          <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="services.move(services.items.value, s, -1)"><Icon name="ph:arrow-up" /></PButton>
          <PButton severity="secondary" text :disabled="i === services.items.value.length - 1" aria-label="Xuống" @click="services.move(services.items.value, s, 1)"><Icon name="ph:arrow-down" /></PButton>
          <PButton label="Sửa dịch vụ" severity="secondary" text @click="openService(s)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
          <PButton severity="danger" text aria-label="Xoá dịch vụ" @click="removeService(s)"><Icon name="ph:trash" /></PButton>
        </div>
      </div>
      <p class="muted">{{ s.description.vi }}</p>

      <table class="list plans">
        <thead>
          <tr><th>Gói</th><th>Số buổi</th><th>Thời hạn</th><th class="num">Giá</th><th /></tr>
        </thead>
        <tbody>
          <tr v-for="(p, k) in plansOf(s)" :key="p.id" class="is-selectable" :class="{ 'is-selected': selectedPlanId === p.id }" @click="selectedPlanId = p.id">
            <td>
              {{ p.name.vi }}
              <span v-if="p.isHighlighted" class="chip"><Icon name="ph:star-duotone" /> Phổ biến</span>
              <span v-if="!p.isVisible" class="chip chip--off">Đang ẩn</span>
              <ConfirmChip v-if="p.needsConfirmation" @confirm="plans.confirm(p)" />
            </td>
            <td>{{ p.sessions ?? 'Không giới hạn' }}</td>
            <td>{{ p.validityDays ? `${p.validityDays} ngày` : '—' }}</td>
            <td class="num">
              <template v-if="promoActive(p)"><s class="muted">{{ money(p.priceVnd) }}</s> {{ money(p.promoPriceVnd) }}</template>
              <template v-else>{{ money(p.priceVnd) }}</template>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="k === 0" aria-label="Lên" @click="plans.move(plansOf(s), p, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="k === plansOf(s).length - 1" aria-label="Xuống" @click="plans.move(plansOf(s), p, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="openPlan(s, p)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xoá" @click="plans.remove(p, p.name.vi)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
      <div>
        <PButton label="Thêm gói" severity="secondary" outlined size="small" @click="openPlan(s)"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
    </section>

    <!-- Goals -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:target-duotone" /> Mục tiêu của khách <span class="chip">{{ goals.items.value.length }}</span></h2>
        <PButton label="Thêm mục tiêu" severity="secondary" outlined size="small" @click="openGoal()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <p class="muted">Hiện ở đầu trang Bảng giá. Khách bấm một mục tiêu thì trang mở dịch vụ phù hợp nhất (dịch vụ đầu tiên bạn chọn).</p>
      <table class="list">
        <tbody>
          <tr v-for="(g, i) in goals.items.value" :key="g.id">
            <td>
              <Icon :name="g.icon" /> <strong>{{ g.name.vi }}</strong>
              <span class="muted"> → {{ g.serviceIds.map(serviceName).join(', ') || 'chưa chọn dịch vụ' }}</span>
              <span v-if="!g.isVisible" class="chip chip--off">Đang ẩn</span>
              <ConfirmChip v-if="g.needsConfirmation" @confirm="goals.confirm(g)" />
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="goals.move(goals.items.value, g, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === goals.items.value.length - 1" aria-label="Xuống" @click="goals.move(goals.items.value, g, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="openGoal(g)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xoá" @click="goals.remove(g, g.name.vi)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- FAQ -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:question-duotone" /> Câu hỏi thường gặp <span class="chip">{{ faqs.items.value.length }}</span></h2>
        <PButton label="Thêm câu hỏi" severity="secondary" outlined size="small" @click="openFaq()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <table class="list">
        <tbody>
          <tr v-for="(f, i) in faqs.items.value" :key="f.id">
            <td>
              <span>
                <strong>{{ f.question.vi }}</strong><br><span class="muted">{{ f.answer.vi }}</span>
                <span v-if="!f.isVisible" class="chip chip--off">Đang ẩn</span>
                <ConfirmChip v-if="f.needsConfirmation" @confirm="faqs.confirm(f)" />
              </span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="faqs.move(faqs.items.value, f, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === faqs.items.value.length - 1" aria-label="Xuống" @click="faqs.move(faqs.items.value, f, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="openFaq(f)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xoá" @click="faqs.remove(f, f.question.vi)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- Trial note -->
    <section v-if="settings" class="panel">
      <h2><Icon name="ph:hand-waving-duotone" /> Lời mời tập thử (cuối trang Bảng giá)</h2>
      <form class="form-grid" @submit.prevent="saveNote">
        <LocalizedField v-model="settings.pricingNote!" label="Nội dung" multiline :rows="2" hint="Hiện dưới dòng &quot;Chưa chắc chọn gói nào?&quot;. Để trống để dùng câu mặc định." />
        <div><PButton type="submit" label="Lưu lời mời" size="small" :loading="savingNote" /></div>
      </form>
    </section>

    <PDialog :visible="!!goal" modal :header="goal?.id ? 'Sửa mục tiêu' : 'Thêm mục tiêu'" :style="{ width: 'min(38rem, 96vw)' }" @update:visible="v => { if (!v) goal = null }">
      <form v-if="goal" class="form-grid" @submit.prevent="saveGoal">
        <LocalizedField v-model="goal.name" label="Tên mục tiêu" required hint="Ngắn gọn, ví dụ: Giảm mỡ, Đau lưng." />
        <AdminField label="Biểu tượng">
          <PSelect v-model="goal.icon" :options="goalIcons" option-label="label" option-value="value" fluid>
            <template #value="{ value }"><span class="icon-opt"><Icon :name="value" /> {{ goalIcons.find(x => x.value === value)?.label ?? value }}</span></template>
            <template #option="{ option }"><span class="icon-opt"><Icon :name="option.value" /> {{ option.label }}</span></template>
          </PSelect>
        </AdminField>
        <AdminField label="Dịch vụ phù hợp" hint="Chọn dịch vụ phù hợp nhất trước; dịch vụ đầu tiên sẽ được mở.">
          <PMultiSelect v-model="goal.serviceIds" :options="services.items.value" :option-label="(s: AdminService) => s.name.vi" option-value="id" display="chip" fluid />
        </AdminField>
        <LocalizedField v-model="goal.advice!" label="Lời khuyên ngắn" multiline :rows="2" hint="Hiện khi khách chọn mục tiêu này." />
        <div class="flag-row">
          <label><PToggleSwitch v-model="goal.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="goal.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="goal = null" />
        </div>
      </form>
    </PDialog>

    <PDialog :visible="!!faq" modal :header="faq?.id ? 'Sửa câu hỏi' : 'Thêm câu hỏi'" :style="{ width: 'min(40rem, 96vw)' }" @update:visible="v => { if (!v) faq = null }">
      <form v-if="faq" class="form-grid" @submit.prevent="saveFaq">
        <LocalizedField v-model="faq.question" label="Câu hỏi" required />
        <LocalizedField v-model="faq.answer" label="Trả lời" required multiline :rows="3" />
        <div class="flag-row">
          <label><PToggleSwitch v-model="faq.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="faq.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="faq = null" />
        </div>
      </form>
    </PDialog>

    <PDialog :visible="!!service" modal :header="service?.id ? 'Sửa dịch vụ' : 'Thêm dịch vụ'" :style="{ width: 'min(46rem, 96vw)' }" @update:visible="v => { if (!v) service = null }">
      <form v-if="service" class="form-grid" @submit.prevent="saveService">
        <LocalizedField v-model="service.name" label="Tên dịch vụ" required />
        <LocalizedField v-model="service.description" label="Mô tả ngắn" multiline :rows="2" hint="Dòng đầu tiên trong thẻ của dịch vụ." />
        <LocalizedField v-model="service.audience!" label="Phù hợp với" multiline :rows="2" hint="Ai nên chọn dịch vụ này. Ví dụ: người mới bắt đầu, người hay đau lưng." />
        <LocalizedList v-model="service.includes" label="Bao gồm" item-label="Mục" hint="Mỗi dòng một điều khách nhận được." />
        <LocalizedField v-model="service.firstSession!" label="Buổi đầu tiên" multiline :rows="2" hint="Khách sẽ làm gì ở buổi đầu, để bớt ngại." />
        <div class="form-grid form-grid--2">
          <LocalizedField v-model="service.format!" label="Hình thức (bảng so sánh)" hint="Ví dụ: 1 kèm 1, Nhóm tối đa 4 người." />
          <AdminField label="Cường độ (bảng so sánh)"><PSelect v-model="service.intensity" :options="intensities" option-label="label" option-value="value" fluid /></AdminField>
        </div>
        <label class="flag-row"><PCheckbox v-model="service.withCoach" binary /> Có huấn luyện viên kèm mỗi buổi</label>
        <label class="flag-row"><PCheckbox v-model="service.forForeignVisitors" binary /> Mở đầu tiên cho khách xem trang bằng tiếng Anh / Trung (vd. vé tập ngày cho khách nước ngoài)</label>
        <AdminField label="Biểu tượng">
          <PSelect v-model="service.icon" :options="icons" option-label="label" option-value="value" fluid>
            <template #value="{ value }"><span class="icon-opt"><Icon :name="value" /> {{ icons.find(x => x.value === value)?.label }}</span></template>
            <template #option="{ option }"><span class="icon-opt"><Icon :name="option.value" /> {{ option.label }}</span></template>
          </PSelect>
        </AdminField>
        <div class="flag-row">
          <label><PToggleSwitch v-model="service.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="service.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="service = null" />
        </div>
      </form>
    </PDialog>

    <PDialog :visible="!!plan" modal :header="plan?.id ? 'Sửa gói tập' : 'Thêm gói tập'" :style="{ width: 'min(42rem, 96vw)' }" @update:visible="v => { if (!v) plan = null }">
      <form v-if="plan" class="form-grid" @submit.prevent="savePlan">
        <LocalizedField v-model="plan.name" label="Tên gói" required hint="Ví dụ: 12 buổi, 3 tháng" />
        <div class="form-grid form-grid--2">
          <AdminField label="Số buổi" hint="Để trống: không giới hạn (vd. tập tự do)."><PInputNumber v-model="plan.sessions" :min="1" fluid /></AdminField>
          <AdminField label="Thời hạn (ngày)" hint="30 = 1 tháng, 90 = 3 tháng."><PInputNumber v-model="plan.validityDays" :min="1" fluid /></AdminField>
          <AdminField label="Giá (₫)" hint="Để trống: hiện &quot;Liên hệ&quot;."><PInputNumber v-model="plan.priceVnd" :min="0" :step="50000" locale="vi-VN" fluid /></AdminField>
          <AdminField label="Giá / buổi (tự tính)"><PInputText :model-value="perSession ?? '—'" disabled fluid /></AdminField>
          <AdminField label="Giá khuyến mãi (₫)"><PInputNumber v-model="plan.promoPriceVnd" :min="0" :step="50000" locale="vi-VN" fluid /></AdminField>
          <AdminField label="Khuyến mãi đến hết ngày" hint="Để trống: áp dụng đến khi xoá giá khuyến mãi."><PInputText v-model="plan.promoUntil" type="date" fluid /></AdminField>
        </div>
        <LocalizedField v-model="plan.note" label="Ghi chú (không bắt buộc)" hint="Ví dụ: Tặng 1 buổi đo InBody." />
        <div class="flag-row">
          <label><PCheckbox v-model="plan.isHighlighted" binary /> Đánh dấu "Phổ biến"</label>
          <label><PToggleSwitch v-model="plan.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="plan.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="plan = null" />
        </div>
      </form>
    </PDialog>
  </div>
</template>

<style scoped>
.vis-toggle { margin-right: 0.5rem; font-size: 0.85rem; color: var(--muted); }
.plans th { font-size: 0.75rem; text-transform: uppercase; letter-spacing: 0.06em; color: var(--muted); }
.plans td:first-child { display: table-cell; }
.icon-opt { display: inline-flex; align-items: center; gap: 0.5rem; }
</style>
