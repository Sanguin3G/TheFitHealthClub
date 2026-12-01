<script setup lang="ts">
// Up to 3 photos on a visitor form. Phones take 5–12 MB photos, so each is shrunk in the browser first
// (long edge 1600 px, JPEG): faster on mobile data, and the server re-encodes it anyway.
const files = defineModel<File[]>({ required: true })
const props = withDefaults(defineProps<{ max?: number, label: string, hint?: string, bad?: boolean, error?: string }>(), { max: 3 })
const { t } = useI18n()
const input = ref<HTMLInputElement>()
const previews = ref<string[]>([])
const busy = ref(false)

watch(files, (list) => {
  previews.value.forEach(u => URL.revokeObjectURL(u))
  previews.value = list.map(f => URL.createObjectURL(f))
}, { immediate: true })
onBeforeUnmount(() => previews.value.forEach(u => URL.revokeObjectURL(u)))

async function shrink(file: File): Promise<File> {
  try {
    const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' })
    const scale = Math.min(1, 1600 / Math.max(bitmap.width, bitmap.height))
    const canvas = document.createElement('canvas')
    canvas.width = Math.round(bitmap.width * scale)
    canvas.height = Math.round(bitmap.height * scale)
    canvas.getContext('2d')!.drawImage(bitmap, 0, 0, canvas.width, canvas.height)
    const blob = await new Promise<Blob | null>(r => canvas.toBlob(r, 'image/jpeg', 0.85))
    return blob ? new File([blob], file.name.replace(/\.\w+$/, '.jpg'), { type: 'image/jpeg' }) : file
  }
  catch { return file } // e.g. HEIC the browser can't read: the server explains it
}

async function pick(e: Event) {
  const chosen = [...((e.target as HTMLInputElement).files ?? [])].slice(0, props.max - files.value.length)
  ;(e.target as HTMLInputElement).value = ''
  busy.value = true
  files.value = [...files.value, ...(await Promise.all(chosen.map(shrink)))]
  busy.value = false
}
const remove = (i: number) => { files.value = files.value.filter((_, k) => k !== i) }
</script>

<template>
  <div class="field" :class="{ 'field--bad': bad }">
    <span>{{ label }}</span>
    <div class="pa">
      <div v-for="(src, i) in previews" :key="src" class="pa__thumb">
        <img :src="src" alt="">
        <button type="button" class="pa__x" :aria-label="t('photos.remove')" @click="remove(i)"><Icon name="ph:x-bold" /></button>
      </div>
      <button v-if="files.length < max" type="button" class="pa__add" :disabled="busy" @click="input?.click()">
        <Icon :name="busy ? 'ph:spinner-gap' : 'ph:camera-plus-duotone'" :class="{ spin: busy }" />
        <span>{{ t('photos.add') }}</span>
      </button>
      <input ref="input" type="file" accept="image/jpeg,image/png,image/webp" multiple hidden @change="pick">
    </div>
    <small v-if="error">{{ error }}</small>
    <small v-else-if="hint" class="muted pa__hint">{{ hint }}</small>
  </div>
</template>

<style scoped>
.pa { display: flex; flex-wrap: wrap; gap: 0.5rem; }
.pa__thumb { position: relative; width: 4.5rem; height: 4.5rem; border-radius: 6px; overflow: hidden; border: 1px solid var(--line); }
.pa__thumb img { width: 100%; height: 100%; object-fit: cover; }
.pa__x {
  position: absolute; top: 0.2rem; right: 0.2rem; display: grid; place-items: center; width: 1.4rem; height: 1.4rem;
  border-radius: 50%; border: 0; cursor: pointer; font-size: 0.7rem; color: #fff; background: rgb(0 0 0 / 0.6);
}
.pa__add {
  width: 4.5rem; height: 4.5rem; display: grid; place-items: center; align-content: center; gap: 0.15rem; cursor: pointer;
  font: inherit; font-size: 0.72rem; color: var(--muted); background: var(--bg); border: 1.5px dashed var(--line); border-radius: 6px;
}
.pa__add .iconify { font-size: 1.4rem; color: var(--accent); }
.pa__add:hover { border-color: var(--accent); color: var(--text); }
.field small.pa__hint { color: var(--muted); }
</style>
