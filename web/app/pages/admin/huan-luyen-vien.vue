<script setup lang="ts">
import type { AdminCoach } from '~/types/admin'
import { emptyText } from '~/types/admin'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const crud = useCrud<AdminCoach>('coaches')
onMounted(crud.load)

const inspector = useInspector()
const selectedId = ref<number | null>(null)
watchEffect(() => {
  const items = crud.items.value
  const sel = items.find(c => c.id === selectedId.value)
  inspector.value = {
    previewPath: '/huan-luyen-vien',
    previewLabel: 'trang Huấn luyện viên',
    stats: [
      { label: 'Đã kiểm tra', value: items.filter(c => !c.needsConfirmation).length, total: items.length },
      { label: 'Có ảnh chân dung', value: items.filter(c => c.photoUrl).length, total: items.length },
      { label: 'Có giới thiệu', value: items.filter(c => c.bio.vi.trim() && !c.bio.vi.includes('đang được cập nhật')).length, total: items.length },
      ...translationStats(items.flatMap(c => [c.role, c.bio])),
    ],
    selected: sel
      ? {
          title: sel.name, subtitle: sel.role.vi, image: sel.photoUrl,
          fields: [
            { label: 'Kinh nghiệm', value: sel.yearsExperience ? `${sel.yearsExperience} năm` : '' },
            { label: 'Chuyên môn', value: sel.specialties.map(s => s.vi).join(', ') },
            { label: 'Chứng chỉ', value: String(sel.certifications.length) },
          ],
          isVisible: sel.isVisible, needsConfirmation: sel.needsConfirmation,
          onToggleVisible: () => crud.save({ ...sel, isVisible: !sel.isVisible }),
          onToggleConfirm: () => crud.save({ ...sel, needsConfirmation: !sel.needsConfirmation }),
          onEdit: () => open(sel),
        }
      : null,
    tips: ['Ảnh chân dung dọc, nền gọn gàng trông chuyên nghiệp nhất.', 'Lớp mà HLV dạy được lấy tự động từ Lịch tập.', 'Vài dòng giới thiệu thật về kinh nghiệm giúp khách tin tưởng hơn.'],
  }
})

const languages = [
  { value: 'vi', label: 'Tiếng Việt' },
  { value: 'en', label: 'English' },
  { value: 'zh', label: '中文' },
]

const blank = (): AdminCoach => ({
  id: 0, name: '', role: emptyText(), bio: emptyText(), photoUrl: null, specialties: [], certifications: [],
  yearsExperience: null, languages: ['vi'], sortOrder: crud.items.value.length + 1, isVisible: true, needsConfirmation: false,
})
const editing = ref<AdminCoach | null>(null)
const closeEditing = useDraft(editing)
const saving = ref(false)
const open = (c?: AdminCoach) => { editing.value = c ? crud.draft(c) : blank() }
async function save() {
  if (!editing.value) return
  saving.value = true
  try { await crud.save(editing.value); editing.value = null }
  finally { saving.value = false }
}
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Huấn luyện viên</h1>
        <p class="muted">Hồ sơ hiện ở trang Huấn luyện viên. Lớp mà HLV dạy được lấy tự động từ Lịch tập.</p>
      </div>
      <div class="page__actions">
        <PButton label="Thêm huấn luyện viên" @click="open()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
    </header>

    <section class="panel">
      <AdminEmpty v-if="!crud.items.value.length && !crud.loading.value" icon="ph:user-circle-plus-duotone" title="Chưa có huấn luyện viên" text="Bấm &quot;Thêm huấn luyện viên&quot; để thêm người đầu tiên: tên, ảnh, chuyên môn." />
      <table class="list">
        <tbody>
          <tr v-for="(c, i) in crud.items.value" :key="c.id" class="is-selectable" :class="{ 'is-selected': selectedId === c.id }" @click="selectedId = c.id">
            <td>
              <img v-if="c.photoUrl" :src="c.photoUrl" alt="" class="thumb">
              <span v-else class="thumb thumb--empty"><Icon name="ph:user-duotone" /></span>
              <span>
                <strong>{{ c.name }}</strong><br>
                <span class="muted">{{ c.role.vi }}</span>
                <span v-if="!c.isVisible" class="chip chip--off">Đang ẩn</span>
                <ConfirmChip v-if="c.needsConfirmation" @confirm="crud.confirm(c)" />
              </span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="crud.move(crud.items.value, c, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === crud.items.value.length - 1" aria-label="Xuống" @click="crud.move(crud.items.value, c, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="open(c)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xóa" @click="crud.remove(c, c.name)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <PDialog :visible="!!editing" modal :header="editing?.id ? 'Sửa huấn luyện viên' : 'Thêm huấn luyện viên'" :style="{ width: 'min(46rem, 96vw)' }" @update:visible="closeEditing">
      <form v-if="editing" class="form-grid" @submit.prevent="save">
        <ImagePicker v-model="editing.photoUrl" label="Ảnh chân dung" hint="Ảnh dọc (4:5) trông đẹp nhất." />
        <div class="form-grid form-grid--2">
          <AdminField label="Họ tên" required><PInputText v-model="editing.name" fluid required /></AdminField>
          <AdminField label="Số năm kinh nghiệm"><PInputNumber v-model="editing.yearsExperience" :min="0" :max="60" fluid /></AdminField>
        </div>
        <LocalizedField v-model="editing.role" label="Vai trò" required hint="Ví dụ: Nhà sáng lập · Huấn luyện viên" />
        <LocalizedField v-model="editing.bio" label="Giới thiệu" multiline :rows="4" />
        <LocalizedList v-model="editing.specialties" label="Chuyên môn" item-label="Chuyên môn" hint="Ví dụ: Giảm mỡ, Pilates phục hồi, Tăng cơ." />
        <LocalizedList v-model="editing.certifications" label="Chứng chỉ" item-label="Chứng chỉ" />
        <AdminField label="Ngôn ngữ có thể hướng dẫn">
          <PMultiSelect v-model="editing.languages" :options="languages" option-label="label" option-value="value" display="chip" fluid />
        </AdminField>
        <div class="flag-row">
          <label><PToggleSwitch v-model="editing.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="editing.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" :loading="saving" />
          <PButton label="Huỷ" severity="secondary" outlined @click="closeEditing" />
        </div>
      </form>
    </PDialog>
  </div>
</template>

<style scoped>
.thumb--empty { display: inline-grid; place-items: center; background: var(--bg-alt); color: var(--muted); font-size: 1.4rem; }
</style>
