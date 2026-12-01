<script setup lang="ts">
import { useToast } from 'primevue/usetoast'

// "Báo lỗi" from inside the admin: goes straight to the developer with the page, browser and last error attached.
const open = defineModel<boolean>({ required: true })
const api = useAdminApi()
const toast = useToast()
const route = useRoute()
const description = ref('')
const contact = ref('')
const photos = ref<File[]>([])
const busy = ref(false)

const last = computed(() => api.lastError.value)
async function send() {
  busy.value = true
  try {
    await api.postForm('report', {
      description: description.value,
      contact: contact.value || null,
      pageUrl: `${window.location.origin}${route.fullPath}`,
      errorCode: last.value?.code ?? null,
    }, photos.value)
    toast.add({ severity: 'success', summary: 'Đã gửi báo lỗi', detail: 'Người phát triển đã nhận được qua email. Cảm ơn bạn!', life: 4000 })
    description.value = ''
    photos.value = []
    open.value = false
  }
  finally { busy.value = false }
}
</script>

<template>
  <PDialog v-model:visible="open" modal header="Báo lỗi cho người phát triển" :style="{ width: 'min(34rem, 96vw)' }">
    <form class="form-grid" @submit.prevent="send">
      <p class="muted">Mô tả bạn đang làm gì và điều gì xảy ra. Trang hiện tại và lỗi gần nhất được gửi kèm tự động.</p>
      <p v-if="last" class="last">
        <Icon name="ph:warning-circle-duotone" /> Lỗi gần nhất: <strong>{{ last.title }}</strong><template v-if="last.code"> · mã {{ last.code }}</template>
      </p>
      <AdminField label="Chuyện gì xảy ra?" required hint="Ví dụ: bấm Lưu ở trang Bảng giá thì hiện lỗi, giá không đổi.">
        <PTextarea v-model="description" rows="4" auto-resize fluid required minlength="10" maxlength="2000" />
      </AdminField>
      <PhotoAttach v-model="photos" label="Ảnh chụp màn hình (không bắt buộc, tối đa 3)" hint="Trên máy tính: Windows + Shift + S để chụp một vùng màn hình, rồi lưu ảnh và chọn ở đây." />
      <AdminField label="Số điện thoại / Zalo để hỏi thêm (không bắt buộc)"><PInputText v-model="contact" fluid /></AdminField>
      <div class="page__actions">
        <PButton type="submit" label="Gửi báo lỗi" :loading="busy" :disabled="description.trim().length < 10"><template #icon><Icon name="ph:paper-plane-tilt" /></template></PButton>
        <PButton label="Huỷ" severity="secondary" outlined @click="open = false" />
      </div>
    </form>
  </PDialog>
</template>

<style scoped>
.last { display: flex; align-items: center; gap: 0.4rem; font-size: 0.88rem; padding: 0.5rem 0.7rem; border-radius: 6px; background: var(--bg-alt); }
</style>
