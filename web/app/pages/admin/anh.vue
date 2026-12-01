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
]
const categoryLabel = (c: MediaCategory) => categories.find(x => x.value === c)?.label ?? c
const byCategory = (c: MediaCategory) => crud.items.value.filter(m => m.category === c)

// Upload one or more photos; each becomes a gallery item in the chosen area.
const uploadCategory = ref<MediaCategory>('Gym')
const fileInput = ref<HTMLInputElement>()
const uploading = ref(0)
async function onFiles(e: Event) {
  const files = [...((e.target as HTMLInputElement).files ?? [])]
  uploading.value = files.length
  for (const file of files) {
    try {
      const img = await api.upload(file)
      const last = byCategory(uploadCategory.value).at(-1)?.sortOrder ?? 0
      await crud.save({
        id: 0, url: img.url, width: img.width, height: img.height, category: uploadCategory.value,
        alt: emptyText(), credit: null, sortOrder: last + 1, isVisible: true, needsConfirmation: false,
      })
    }
    catch { /* toast already shown */ }
    finally { uploading.value-- }
  }
  if (fileInput.value) fileInput.value.value = ''
}

// Edit dialog
const editing = ref<AdminMedia | null>(null)
const open = (m: AdminMedia) => { editing.value = JSON.parse(JSON.stringify(m)) }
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
      <div class="page__actions">
        <PSelect v-model="uploadCategory" :options="categories" option-label="label" option-value="value" aria-label="Khu" />
        <input ref="fileInput" type="file" accept="image/jpeg,image/png,image/webp" multiple hidden @change="onFiles">
        <PButton :label="uploading ? `Đang tải ${uploading} ảnh…` : 'Tải ảnh lên'" :loading="uploading > 0" @click="fileInput?.click()">
          <template #icon><Icon name="ph:upload-simple" /></template>
        </PButton>
      </div>
    </header>

    <section v-for="c in categories" :key="c.value" class="panel">
      <div class="panel__head">
        <h2>{{ c.label }} <span class="chip">{{ byCategory(c.value).length }} ảnh</span></h2>
      </div>
      <p v-if="!byCategory(c.value).length" class="muted">Chưa có ảnh.</p>
      <table v-else class="list">
        <tbody>
          <tr v-for="(m, i) in byCategory(c.value)" :key="m.id">
            <td>
              <img :src="m.url" alt="" class="thumb">
              <span>
                {{ m.alt.vi || 'Chưa có chú thích' }}
                <span v-if="i === 0" class="chip">Ảnh lớn</span>
                <span v-if="!m.isVisible" class="chip chip--off">Đang ẩn</span>
                <span v-if="m.needsConfirmation" class="chip chip--warn">Cần xác nhận</span>
              </span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton v-tooltip.top="'Lên'" severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="crud.move(byCategory(c.value), m, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton v-tooltip.top="'Xuống'" severity="secondary" text :disabled="i === byCategory(c.value).length - 1" aria-label="Xuống" @click="crud.move(byCategory(c.value), m, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="open(m)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton v-tooltip.top="'Xoá'" severity="danger" text aria-label="Xoá" @click="crud.remove(m, m.alt.vi || 'ảnh')"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <PDialog :visible="!!editing" modal header="Sửa ảnh" :style="{ width: 'min(40rem, 95vw)' }" @update:visible="v => { if (!v) editing = null }">
      <form v-if="editing" class="form-grid" @submit.prevent="saveEdit">
        <img :src="editing.url" alt="" class="dialog-img">
        <LocalizedField v-model="editing.alt" label="Chú thích" hint="Hiện dưới ảnh và đọc cho người khiếm thị." />
        <AdminField label="Khu"><PSelect v-model="editing.category" :options="categories" option-label="label" option-value="value" fluid /></AdminField>
        <AdminField label="Nguồn ảnh (không bắt buộc)"><PInputText v-model="editing.credit" fluid /></AdminField>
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
.dialog-img { width: 100%; max-height: 16rem; object-fit: contain; background: var(--bg-alt); border-radius: 6px; }
</style>
