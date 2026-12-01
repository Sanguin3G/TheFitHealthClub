<script setup lang="ts">
import type { LocalizedText } from '~/types/site'

// A short list of three-language items (specialties, certifications…), with add / remove.
const model = defineModel<LocalizedText[]>({ required: true })
defineProps<{ label: string, hint?: string, itemLabel: string }>()

const add = () => { model.value = [...model.value, { vi: '', en: '', zh: '' }] }
const remove = (i: number) => { model.value = model.value.filter((_, k) => k !== i) }
const set = (i: number, value: LocalizedText | null) => {
  model.value = model.value.map((x, k) => (k === i ? (value ?? { vi: '' }) : x))
}
</script>

<template>
  <AdminField :label="label" :hint="hint">
    <div class="ll">
      <div v-for="(item, i) in model" :key="i" class="ll__item">
        <LocalizedField :model-value="item" :label="`${itemLabel} ${i + 1}`" @update:model-value="set(i, $event)" />
        <PButton label="Bỏ" severity="secondary" text size="small" class="ll__remove" @click="remove(i)" />
      </div>
      <PButton :label="`Thêm ${itemLabel.toLowerCase()}`" severity="secondary" outlined size="small" class="ll__add" @click="add">
        <template #icon><Icon name="ph:plus" /></template>
      </PButton>
    </div>
  </AdminField>
</template>

<style scoped>
.ll { display: grid; gap: 0.75rem; }
.ll__item { display: grid; grid-template-columns: 1fr auto; gap: 0.5rem; align-items: start; padding: 0.75rem; border: 1px dashed var(--line); border-radius: 6px; }
.ll__remove { margin-top: 1.4rem; }
.ll__add { justify-self: start; gap: 0.4rem; }
</style>
