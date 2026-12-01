<script setup lang="ts">
import type { StoredImage } from '~/types/admin'

// Shows the current image; "Tải ảnh lên" uploads a new one (converted to WebP on the server).
const model = defineModel<string | null>({ required: true })
const props = defineProps<{ label: string, hint?: string, round?: boolean }>()
const emit = defineEmits<{ uploaded: [image: StoredImage] }>()

const api = useAdminApi()
const input = ref<HTMLInputElement>()
const busy = ref(false)

async function onFile(e: Event) {
  const file = (e.target as HTMLInputElement).files?.[0]
  if (!file) return
  busy.value = true
  try {
    const image = await api.upload(file)
    model.value = image.url
    emit('uploaded', image)
  }
  finally {
    busy.value = false
    if (input.value) input.value.value = ''
  }
}
</script>

<template>
  <AdminField :label="props.label" :hint="props.hint ?? 'JPG, PNG hoặc WebP, tối đa 15 MB. Ảnh được tự động thu nhỏ và xoá thông tin vị trí.'">
    <div class="ip">
      <div class="ip__preview" :class="{ 'ip__preview--round': round }">
        <img v-if="model" :src="model" alt="">
        <Icon v-else name="ph:image-duotone" class="ip__empty" />
      </div>
      <div class="ip__actions">
        <input ref="input" type="file" accept="image/jpeg,image/png,image/webp" hidden @change="onFile">
        <PButton :label="model ? 'Đổi ảnh' : 'Tải ảnh lên'" :loading="busy" size="small" @click="input?.click()">
          <template #icon><Icon name="ph:upload-simple" /></template>
        </PButton>
        <PButton v-if="model" label="Bỏ ảnh" severity="secondary" text size="small" @click="model = null" />
      </div>
    </div>
  </AdminField>
</template>

<style scoped>
.ip { display: flex; align-items: center; gap: 1rem; }
.ip__preview { width: 7rem; aspect-ratio: 4 / 3; border-radius: 6px; overflow: hidden; background: var(--bg-alt); border: 1px solid var(--line); display: grid; place-items: center; flex-shrink: 0; }
.ip__preview--round { width: 5rem; aspect-ratio: 1; border-radius: 50%; }
.ip__preview img { width: 100%; height: 100%; object-fit: cover; }
.ip__empty { font-size: 1.8rem; color: var(--muted); }
.ip__actions { display: flex; flex-wrap: wrap; gap: 0.5rem; }
.ip__actions :deep(.p-button) { gap: 0.4rem; }
</style>
