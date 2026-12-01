<script setup lang="ts">
import type { StoredImage } from '~/types/admin'

// Current image + a drop zone to replace it. The new image is live on the site as soon as the form is saved.
const model = defineModel<string | null>({ required: true })
defineProps<{ label: string, hint?: string, round?: boolean }>()
const emit = defineEmits<{ uploaded: [image: StoredImage] }>()

function onUploaded(image: StoredImage) {
  model.value = image.url
  emit('uploaded', image)
}
</script>

<template>
  <AdminField :label="label" :hint="hint">
    <div class="ip">
      <div class="ip__preview" :class="{ 'ip__preview--round': round }">
        <img v-if="model" :src="model" alt="">
        <Icon v-else name="ph:image-duotone" class="ip__empty" />
      </div>
      <div class="ip__side">
        <DropZone compact :label="model ? 'Kéo ảnh mới vào đây để thay' : 'Kéo ảnh vào đây hoặc bấm để chọn'" @uploaded="onUploaded" />
        <button v-if="model" type="button" class="ip__remove" @click="model = null"><Icon name="ph:x" /> Bỏ ảnh này</button>
      </div>
    </div>
  </AdminField>
</template>

<style scoped>
.ip { display: flex; align-items: flex-start; gap: 1rem; }
.ip__preview { width: 7rem; aspect-ratio: 4 / 3; border-radius: 6px; overflow: hidden; background: var(--bg-alt); border: 1px solid var(--line); display: grid; place-items: center; flex-shrink: 0; }
.ip__preview--round { width: 5rem; aspect-ratio: 1; border-radius: 50%; }
.ip__preview img { width: 100%; height: 100%; object-fit: cover; }
.ip__empty { font-size: 1.8rem; color: var(--muted); }
.ip__side { flex: 1; display: grid; gap: 0.4rem; min-width: 0; }
.ip__remove { justify-self: start; display: inline-flex; align-items: center; gap: 0.3rem; font: inherit; font-size: 0.82rem; color: var(--muted); background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline; }
</style>
