<script setup lang="ts">
import type { AdminMedia } from '~/types/admin'
import { emptyText } from '~/types/admin'
import type { MediaCategory } from '~/types/site'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const crud = useCrud<AdminMedia>('media')
onMounted(crud.load)

const categories: { value: MediaCategory, label: string }[] = [
  { value: 'Gym', label: 'Khu gym' },
  { value: 'Pilates', label: 'Phòng Pilates' },
  { value: 'Space', label: 'Lễ tân & khu nghỉ' },
  { value: 'Team', label: 'Đội ngũ' },
  { value: 'Moments', label: 'Khoảnh khắc tập luyện' },
]
const categoryLabel = (c: MediaCategory) => categories.find(x => x.value === c)?.label ?? c
const byCategory = (c: MediaCategory) => crud.items.value.filter(m => m.category === c)

// Each uploaded photo becomes a gallery item in the chosen area, live on the site right away.
const uploadCategory = ref<MediaCategory>('Gym')
async function onUploaded(img: { url: string, width: number, height: number }) {
  const last = byCategory(uploadCategory.value).at(-1)?.sortOrder ?? 0
  await crud.save({
    id: 0, url: img.url, width: img.width, height: img.height, category: uploadCategory.value,
    alt: emptyText(), credit: null, sortOrder: last + 1, isVisible: true, needsConfirmation: false,
  })
}

// Inspector: status bars, the clicked photo, tips, preview of the public page.
const inspector = useInspector()
const selectedId = ref<number | null>(null)
const onlyMissing = ref(false)
const shown = (c: MediaCategory) => byCategory(c).filter(m => !onlyMissing.value || !m.alt.vi.trim())
async function quickSave(m: AdminMedia, patch: Partial<AdminMedia>) { await crud.save({ ...m, ...patch }) }
watchEffect(() => {
  const items = crud.items.value
  const sel = items.find(m => m.id === selectedId.value)
  inspector.value = {
    previewPath: '/khong-gian',
    previewLabel: 'trang Không gian',
    stats: [
      { label: 'Đã kiểm tra', value: items.filter(m => !m.needsConfirmation).length, total: items.length },
      { label: 'Có chú thích', value: items.filter(m => m.alt.vi.trim()).length, total: items.length, onClick: () => { onlyMissing.value = !onlyMissing.value } },
      ...translationStats(items.map(m => m.alt)),
    ],
    selected: sel
      ? {
          title: sel.alt.vi || 'Ảnh chưa có chú thích', subtitle: categoryLabel(sel.category), image: sel.url,
          fields: [{ label: 'Kích thước', value: `${sel.width} × ${sel.height}` }, { label: 'Nguồn', value: sel.credit ?? '' }, { label: 'Thứ tự', value: String(byCategory(sel.category).indexOf(sel) + 1) }],
          isVisible: sel.isVisible, needsConfirmation: sel.needsConfirmation,
          onToggleVisible: () => quickSave(sel, { isVisible: !sel.isVisible }),
          onToggleConfirm: () => quickSave(sel, { needsConfirmation: !sel.needsConfirmation }),
          onEdit: () => open(sel),
        }
      : null,
    tips: ['Ảnh đầu tiên của mỗi khu là ảnh lớn trên trang. Dùng mũi tên để đổi thứ tự.', 'Chú thích ngắn gọn giúp khách và Google hiểu ảnh.', 'Bấm "Có chú thích" để chỉ hiện ảnh còn thiếu chú thích.'],
  }
})

// Edit dialog
const editing = ref<AdminMedia | null>(null)
const closeEditing = useDraft(editing)
const open = (m: AdminMedia) => { editing.value = crud.draft(m) }
async function saveEdit() {
  if (!editing.value) return
  await crud.save(editing.value)
  editing.value = null
}
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Ảnh</h1>
        <p class="muted">Ảnh hiện ở trang Không gian và trang chủ. Ảnh đầu tiên của mỗi khu là ảnh lớn.</p>
      </div>
    </header>

    <section class="panel">
      <h2><Icon name="ph:plus-circle-duotone" /> Thêm ảnh</h2>
      <AdminField label="Ảnh mới sẽ vào khu">
        <PSelect v-model="uploadCategory" :options="categories" option-label="label" option-value="value" class="upload-cat" />
      </AdminField>
      <DropZone multiple @uploaded="onUploaded" />
    </section>

    <section v-for="c in categories" :key="c.value" class="panel">
      <div class="panel__head">
        <h2>{{ c.label }} <span class="chip">{{ byCategory(c.value).length }} ảnh</span></h2>
      </div>
      <p v-if="c.value === 'Moments'" class="muted moments-hint">Ảnh dọc các huấn luyện viên đang tập. Hiện nguyên ảnh (không cắt ngang) thành một dải ảnh ở trang chủ, trang Không gian và trang Huấn luyện viên. Đẹp nhất khi có 4 đến 8 ảnh. Chưa có ảnh nào thì dải ảnh tự ẩn.</p>
      <p v-if="!shown(c.value).length" class="muted">{{ onlyMissing ? 'Không có ảnh thiếu chú thích.' : 'Chưa có ảnh.' }}</p>
      <table v-else class="list">
        <tbody>
          <tr v-for="(m, i) in shown(c.value)" :key="m.id" class="is-selectable" :class="{ 'is-selected': selectedId === m.id }" @click="selectedId = m.id">
            <td>
              <img :src="m.url" alt="" class="thumb">
              <span>
                {{ m.alt.vi || 'Chưa có chú thích' }}
                <span v-if="i === 0" class="chip">Ảnh lớn</span>
                <span v-if="!m.isVisible" class="chip chip--off">Đang ẩn</span>
                <ConfirmChip v-if="m.needsConfirmation" @confirm="crud.confirm(m)" />
              </span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton v-tooltip.top="'Lên'" severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="crud.move(byCategory(c.value), m, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton v-tooltip.top="'Xuống'" severity="secondary" text :disabled="i === byCategory(c.value).length - 1" aria-label="Xuống" @click="crud.move(byCategory(c.value), m, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="open(m)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton v-tooltip.top="'Xóa'" severity="danger" text aria-label="Xóa" @click="crud.remove(m, m.alt.vi || 'ảnh')"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <PDialog :visible="!!editing" modal header="Sửa ảnh" :style="{ width: 'min(40rem, 95vw)' }" @update:visible="closeEditing">
      <form v-if="editing" class="form-grid" @submit.prevent="saveEdit">
        <img :src="editing.url" alt="" class="dialog-img">
        <LocalizedField v-model="editing.alt" label="Chú thích" hint="Hiện dưới ảnh và đọc cho người khiếm thị." />
        <AdminField label="Khu"><PSelect v-model="editing.category" :options="categories" option-label="label" option-value="value" fluid /></AdminField>
        <AdminField label="Nguồn ảnh (không bắt buộc)"><PInputText v-model="editing.credit" fluid /></AdminField>
        <div class="flag-row">
          <label><PToggleSwitch v-model="editing.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="editing.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="closeEditing" />
        </div>
      </form>
    </PDialog>
  </div>
</template>

<style scoped>
.upload-cat { min-width: 14rem; }
.moments-hint { margin: -0.25rem 0 0.75rem; max-width: 70ch; }
.dialog-img { width: 100%; max-height: 16rem; object-fit: contain; background: var(--bg-alt); border-radius: 6px; }
</style>
