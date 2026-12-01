<script setup lang="ts">
import type { AdminReview } from '~/types/admin'
import type { ReviewSource } from '~/types/site'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const crud = useCrud<AdminReview>('reviews')
onMounted(crud.load)

const inspector = useInspector()
const selectedId = ref<number | null>(null)
watchEffect(() => {
  const items = crud.items.value
  const sel = items.find(r => r.id === selectedId.value)
  inspector.value = {
    previewPath: '/danh-gia',
    previewLabel: 'trang Đánh giá',
    stats: [
      { label: 'Đang hiện', value: items.filter(r => r.isVisible).length, total: items.length },
      { label: 'Có link bài gốc', value: items.filter(r => r.sourceUrl).length, total: items.length },
      { label: 'Đã xác nhận', value: items.filter(r => !r.needsConfirmation).length, total: items.length },
    ],
    selected: sel
      ? {
          title: sel.authorName, subtitle: `${'★'.repeat(sel.rating)} · ${src(sel.source).label}`,
          fields: [
            { label: 'Ngày', value: sel.reviewedOn?.split('-').reverse().join('/') ?? '' },
            { label: 'Ngôn ngữ', value: languages.find(l => l.value === sel.language)?.label ?? sel.language },
            { label: 'Link gốc', value: sel.sourceUrl ? 'Có' : 'Chưa có' },
          ],
          isVisible: sel.isVisible, needsConfirmation: sel.needsConfirmation,
          onToggleVisible: () => crud.save({ ...sel, isVisible: !sel.isVisible }),
          onToggleConfirm: () => crud.save({ ...sel, needsConfirmation: !sel.needsConfirmation }),
          onEdit: () => open(sel),
        }
      : null,
    tips: ['Chép nguyên văn lời khách và dán link bài gốc để khách khác tự kiểm chứng.', 'Điểm và số lượt đánh giá Google nhập ở Thông tin chung, kèm ngày cập nhật.', 'Đánh giá của chủ / nhân viên luôn bị ẩn.'],
  }
})

const sources: { value: ReviewSource, label: string, icon: string }[] = [
  { value: 'Google', label: 'Google', icon: 'simple-icons:google' },
  { value: 'Facebook', label: 'Facebook', icon: 'simple-icons:facebook' },
  { value: 'Zalo', label: 'Zalo', icon: 'simple-icons:zalo' },
  { value: 'Website', label: 'Trang web', icon: 'ph:globe-duotone' },
  { value: 'InPerson', label: 'Tại phòng tập', icon: 'ph:handshake-duotone' },
]
const languages = [{ value: 'vi', label: 'Tiếng Việt' }, { value: 'en', label: 'English' }, { value: 'zh', label: '中文' }]
const src = (s: ReviewSource) => sources.find(x => x.value === s)!

const editing = ref<AdminReview | null>(null)
const open = (r?: AdminReview) => {
  editing.value = r
    ? JSON.parse(JSON.stringify(r))
    : { id: 0, authorName: '', source: 'Google', externalId: null, rating: 5, text: '', language: 'vi', sourceUrl: null, reviewedOn: null, sortOrder: crud.items.value.length + 1, isVisible: true, needsConfirmation: false }
}
async function save() {
  if (!editing.value) return
  await crud.save({ ...editing.value, reviewedOn: editing.value.reviewedOn || null, sourceUrl: editing.value.sourceUrl || null })
  editing.value = null
}
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Đánh giá</h1>
        <p class="muted">
          Chép đánh giá của khách từ Google, Facebook, Zalo vào đây (kèm link gốc nếu có).
          Đánh giá của chủ / nhân viên được ẩn tự động theo danh sách tên ở <NuxtLink to="/admin/thong-tin">Thông tin chung</NuxtLink>.
        </p>
      </div>
      <div class="page__actions">
        <PButton label="Thêm đánh giá" @click="open()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
    </header>

    <section class="panel">
      <p v-if="!crud.items.value.length && !crud.loading.value" class="muted">Chưa có đánh giá.</p>
      <table class="list">
        <tbody>
          <tr v-for="(r, i) in crud.items.value" :key="r.id" class="is-selectable" :class="{ 'is-selected': selectedId === r.id }" @click="selectedId = r.id">
            <td>
              <Icon :name="src(r.source).icon" />
              <span>
                <strong>{{ r.authorName }}</strong> <span class="stars">{{ '★'.repeat(r.rating) }}</span><br>
                <span class="muted quote">"{{ r.text }}"</span>
                <span v-if="!r.isVisible" class="chip chip--off">Đang ẩn</span>
                <span v-if="r.needsConfirmation" class="chip chip--warn">Cần xác nhận</span>
              </span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="crud.move(crud.items.value, r, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === crud.items.value.length - 1" aria-label="Xuống" @click="crud.move(crud.items.value, r, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="open(r)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xoá" @click="crud.remove(r, r.authorName)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <PDialog :visible="!!editing" modal :header="editing?.id ? 'Sửa đánh giá' : 'Thêm đánh giá'" :style="{ width: 'min(40rem, 96vw)' }" @update:visible="v => { if (!v) editing = null }">
      <form v-if="editing" class="form-grid" @submit.prevent="save">
        <div class="form-grid form-grid--2">
          <AdminField label="Tên khách" required><PInputText v-model="editing.authorName" fluid required /></AdminField>
          <AdminField label="Nguồn">
            <PSelect v-model="editing.source" :options="sources" option-label="label" option-value="value" fluid>
              <template #option="{ option }"><span class="src-opt"><Icon :name="option.icon" /> {{ option.label }}</span></template>
            </PSelect>
          </AdminField>
          <AdminField label="Số sao"><PRating v-model="editing.rating" :cancel="false" /></AdminField>
          <AdminField label="Ngày đánh giá"><PInputText v-model="editing.reviewedOn" type="date" fluid /></AdminField>
        </div>
        <AdminField label="Nội dung" required hint="Giữ nguyên lời khách viết."><PTextarea v-model="editing.text" rows="4" auto-resize fluid required /></AdminField>
        <div class="form-grid form-grid--2">
          <AdminField label="Ngôn ngữ của đánh giá"><PSelect v-model="editing.language" :options="languages" option-label="label" option-value="value" fluid /></AdminField>
          <AdminField label="Link bài gốc" hint="Khách bấm vào để xem đánh giá gốc."><PInputText v-model="editing.sourceUrl" fluid /></AdminField>
        </div>
        <div class="flag-row">
          <label><PToggleSwitch v-model="editing.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="editing.needsConfirmation" binary /> Cần xác nhận</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="editing = null" />
        </div>
      </form>
    </PDialog>
  </div>
</template>

<style scoped>
.stars { color: var(--accent); letter-spacing: 0.1em; font-size: 0.85rem; }
.quote { display: inline-block; max-width: 60ch; font-size: 0.9rem; }
.src-opt { display: inline-flex; align-items: center; gap: 0.5rem; }
</style>
