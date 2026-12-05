<script setup lang="ts">
import type { StoredImage } from '~/types/admin'

// Big, obvious upload area: drag & drop, click to choose, or paste (Ctrl+V) a copied photo.
// Each file uploads on its own with its own progress line; errors don't stop the others.
const props = defineProps<{ multiple?: boolean, compact?: boolean, label?: string }>()
const emit = defineEmits<{ uploaded: [image: StoredImage, file: File] }>()

const api = useAdminApi()
const input = ref<HTMLInputElement>()
const over = ref(false)
const jobs = ref<{ name: string, state: 'up' | 'ok' | 'err', message?: string }[]>([])
const accept = 'image/jpeg,image/png,image/webp'

async function handle(files: File[]) {
  const images = files.filter(f => accept.split(',').includes(f.type))
  if (!images.length) return
  for (const file of props.multiple ? images : images.slice(0, 1)) {
    const job = { name: file.name || 'Ảnh dán', state: 'up' as const }
    jobs.value = [...jobs.value, job]
    const i = jobs.value.length - 1
    try {
      const img = await api.upload(file)
      jobs.value[i] = { ...job, state: 'ok' }
      emit('uploaded', img, file)
    }
    catch (e) {
      jobs.value[i] = { ...job, state: 'err', message: api.problemText(e) }
    }
  }
  setTimeout(() => { jobs.value = jobs.value.filter(j => j.state !== 'ok') }, 4000)
}

const onDrop = (e: DragEvent) => { over.value = false; handle([...(e.dataTransfer?.files ?? [])]) }
const onPick = (e: Event) => { handle([...((e.target as HTMLInputElement).files ?? [])]); (e.target as HTMLInputElement).value = '' }
const onPaste = (e: ClipboardEvent) => {
  const files = [...(e.clipboardData?.files ?? [])]
  if (files.length) { e.preventDefault(); handle(files) }
}
</script>

<template>
  <div class="dz-wrap">
    <div
      class="dz"
      :class="{ 'dz--over': over, 'dz--compact': compact }"
      role="button"
      tabindex="0"
      :aria-label="label ?? 'Tải ảnh lên'"
      @click="input?.click()"
      @keydown.enter.prevent="input?.click()"
      @keydown.space.prevent="input?.click()"
      @dragover.prevent="over = true"
      @dragleave="over = false"
      @drop.prevent="onDrop"
      @paste="onPaste"
    >
      <input ref="input" type="file" :accept="accept" :multiple="multiple" hidden @change="onPick">
      <Icon name="ph:cloud-arrow-up-duotone" class="dz__icon" />
      <span class="dz__text">
        <strong>{{ label ?? (multiple ? 'Kéo ảnh vào đây hoặc bấm để chọn' : 'Kéo ảnh vào đây hoặc bấm để chọn ảnh') }}</strong>
        <span v-if="!compact" class="muted">JPG, PNG, WebP · tối đa 15 MB mỗi ảnh · có thể dán ảnh (Ctrl+V). Ảnh tự thu nhỏ và xóa thông tin vị trí.</span>
      </span>
    </div>
    <ul v-if="jobs.length" class="dz__jobs">
      <li v-for="(j, i) in jobs" :key="i" :class="`is-${j.state}`">
        <Icon :name="j.state === 'up' ? 'ph:spinner-gap' : j.state === 'ok' ? 'ph:check-circle-duotone' : 'ph:warning-circle-duotone'" :class="{ spin: j.state === 'up' }" />
        <span>{{ j.name }}</span>
        <span class="muted">{{ j.state === 'up' ? 'Đang tải…' : j.state === 'ok' ? 'Xong' : j.message }}</span>
      </li>
    </ul>
  </div>
</template>

<style scoped>
.dz-wrap { display: grid; gap: 0.5rem; }
.dz {
  display: flex; align-items: center; gap: 1rem; padding: 1.25rem 1.5rem; cursor: pointer;
  border: 2px dashed color-mix(in srgb, var(--accent) 55%, var(--line)); border-radius: 10px;
  background: color-mix(in srgb, var(--accent) 5%, var(--surface)); transition: background 0.15s ease, border-color 0.15s ease;
}
.dz:hover, .dz:focus-visible, .dz--over { border-color: var(--accent); background: color-mix(in srgb, var(--accent) 12%, var(--surface)); }
.dz--compact { padding: 0.75rem 1rem; gap: 0.75rem; }
.dz__icon { font-size: 2.2rem; color: var(--accent); flex-shrink: 0; }
.dz--compact .dz__icon { font-size: 1.6rem; }
.dz__text { display: grid; gap: 0.2rem; }
.dz__text .muted { font-size: 0.82rem; }
.dz__jobs { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.25rem; font-size: 0.85rem; }
.dz__jobs li { display: flex; align-items: center; gap: 0.5rem; }
.is-err { color: #b03a2e; }
.is-ok { color: #2d634d; }
.spin { animation: spin 1s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
</style>
