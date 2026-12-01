<script setup lang="ts">
import type { AdminPlan, AdminService } from '~/types/admin'
import { emptyText } from '~/types/admin'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const services = useCrud<AdminService>('services')
const plans = useCrud<AdminPlan>('plans')
onMounted(() => Promise.all([services.load(), plans.load()]))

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
    ? JSON.parse(JSON.stringify(s))
    : { id: 0, name: emptyText(), description: emptyText(), icon: 'ph:barbell-duotone', sortOrder: services.items.value.length + 1, isVisible: true, needsConfirmation: false }
}
async function saveService() {
  if (!service.value) return
  await services.save(service.value)
  service.value = null
}
async function removeService(s: AdminService) {
  if (await services.remove(s, s.name.vi)) plans.items.value = plans.items.value.filter(p => p.serviceId !== s.id)
}

// Plan dialog
const plan = ref<AdminPlan | null>(null)
const openPlan = (s: AdminService, p?: AdminPlan) => {
  plan.value = p
    ? JSON.parse(JSON.stringify(p))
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
      { label: 'Gói đã xác nhận', value: all.filter(p => !p.needsConfirmation).length, total: all.length },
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
          <span v-if="s.needsConfirmation" class="chip chip--warn">Cần xác nhận</span>
        </h2>
        <div class="row-actions">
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
              <span v-if="p.needsConfirmation" class="chip chip--warn">Cần xác nhận</span>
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

    <PDialog :visible="!!service" modal :header="service?.id ? 'Sửa dịch vụ' : 'Thêm dịch vụ'" :style="{ width: 'min(40rem, 96vw)' }" @update:visible="v => { if (!v) service = null }">
      <form v-if="service" class="form-grid" @submit.prevent="saveService">
        <LocalizedField v-model="service.name" label="Tên dịch vụ" required />
        <LocalizedField v-model="service.description" label="Mô tả ngắn" multiline :rows="2" />
        <AdminField label="Biểu tượng">
          <PSelect v-model="service.icon" :options="icons" option-label="label" option-value="value" fluid>
            <template #value="{ value }"><span class="icon-opt"><Icon :name="value" /> {{ icons.find(x => x.value === value)?.label }}</span></template>
            <template #option="{ option }"><span class="icon-opt"><Icon :name="option.value" /> {{ option.label }}</span></template>
          </PSelect>
        </AdminField>
        <div class="flag-row">
          <label><PToggleSwitch v-model="service.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="service.needsConfirmation" binary /> Cần xác nhận</label>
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
          <label><PCheckbox v-model="plan.needsConfirmation" binary /> Cần xác nhận</label>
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
.plans th { font-size: 0.75rem; text-transform: uppercase; letter-spacing: 0.06em; color: var(--muted); }
.plans td:first-child { display: table-cell; }
.icon-opt { display: inline-flex; align-items: center; gap: 0.5rem; }
</style>
