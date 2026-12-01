<script setup lang="ts">
import type { LocalizedText } from '~/types/site'

// One text in three languages. Vietnamese is required; English/Chinese fall back to Vietnamese on the site when empty.
const model = defineModel<LocalizedText | null>({ required: true })
const props = defineProps<{ label: string, hint?: string, multiline?: boolean, required?: boolean, rows?: number }>()

const langs = [
  { key: 'vi', flag: 'flag:vn-4x3', name: 'Tiếng Việt' },
  { key: 'en', flag: 'flag:gb-4x3', name: 'English' },
  { key: 'zh', flag: 'flag:cn-4x3', name: '中文' },
] as const

function update(key: 'vi' | 'en' | 'zh', value: string) {
  model.value = { vi: '', en: '', zh: '', ...(model.value ?? {}), [key]: value }
}
const missing = computed(() => langs.filter(l => l.key !== 'vi' && model.value?.vi && !model.value?.[l.key]?.trim()).map(l => l.name))
</script>

<template>
  <AdminField :label="props.label" :required="props.required" :hint="props.hint">
    <div class="lf">
      <label v-for="l in langs" :key="l.key" class="lf__row">
        <span class="lf__lang" :title="l.name"><Icon :name="l.flag" class="flag" /> {{ l.key.toUpperCase() }}</span>
        <PTextarea
          v-if="multiline"
          :model-value="model?.[l.key] ?? ''"
          :rows="rows ?? 3"
          auto-resize
          fluid
          :lang="l.key"
          @update:model-value="update(l.key, $event)"
        />
        <PInputText
          v-else
          :model-value="model?.[l.key] ?? ''"
          fluid
          :lang="l.key"
          @update:model-value="update(l.key, $event ?? '')"
        />
      </label>
    </div>
    <small v-if="missing.length" class="lf__missing">Chưa có bản {{ missing.join(', ') }} — trang sẽ hiện tiếng Việt thay thế.</small>
  </AdminField>
</template>

<style scoped>
.lf { display: grid; gap: 0.4rem; }
.lf__row { display: grid; grid-template-columns: 3.6rem 1fr; gap: 0.5rem; align-items: start; }
.lf__lang { display: inline-flex; align-items: center; gap: 0.3rem; font-size: 0.75rem; color: var(--muted); padding-top: 0.6rem; }
.lf__missing { color: #a5672a; font-size: 0.78rem; }
</style>
