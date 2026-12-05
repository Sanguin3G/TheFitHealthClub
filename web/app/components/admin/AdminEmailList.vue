<script setup lang="ts">
import { useToast } from 'primevue/usetoast'

// A list of email addresses: type one, press Enter or Thêm, remove with ×.
// A typed address is also added when the field loses focus, so "Lưu" never silently drops it.
const model = defineModel<string[]>({ required: true })
// allowDomain: also accepts a whole domain ("@spam.com" or "spam.com"), stored as "@spam.com" (blocked senders).
const props = withDefaults(defineProps<{ placeholder?: string, allowDomain?: boolean }>(), { placeholder: 'ten@gmail.com', allowDomain: false })

const toast = useToast()
const draft = ref('')
const looksLikeEmail = (s: string) => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(s)
const looksLikeDomain = (s: string) => /^@?[^\s@]+\.[^\s@]+$/.test(s)

function add(fromBlur = false) {
  let email = draft.value.trim()
  if (!email) return
  if (props.allowDomain && !looksLikeEmail(email) && looksLikeDomain(email)) email = `@${email.replace(/^@/, '').toLowerCase()}`
  else if (!looksLikeEmail(email)) {
    if (!fromBlur) toast.add({ severity: 'warn', summary: 'Email chưa đúng dạng', detail: props.allowDomain ? 'Ví dụ: ten@spam.com, hoặc @spam.com để chặn cả tên miền' : 'Ví dụ: ten@gmail.com', life: 4000 })
    return
  }
  if (!model.value.some(e => e.toLowerCase() === email.toLowerCase())) model.value = [...model.value, email]
  draft.value = ''
}
const remove = (i: number) => { model.value = model.value.filter((_, k) => k !== i) }
</script>

<template>
  <div class="elist">
    <div class="elist__add">
      <PInputText v-model="draft" :type="allowDomain ? 'text' : 'email'" :placeholder="placeholder" fluid @keydown.enter.prevent="add()" @blur="add(true)" />
      <PButton label="Thêm" severity="secondary" outlined type="button" @click="add()"><template #icon><Icon name="ph:plus" /></template></PButton>
    </div>
    <div v-if="model.length" class="elist__chips">
      <span v-for="(email, i) in model" :key="email" class="chip">
        {{ email }}
        <button type="button" class="elist__x" :aria-label="`Bỏ ${email}`" @click="remove(i)"><Icon name="ph:x" /></button>
      </span>
    </div>
  </div>
</template>

<style scoped>
.elist { display: grid; gap: 0.5rem; }
.elist__add { display: flex; gap: 0.5rem; align-items: center; max-width: 28rem; }
.elist__add .p-button { white-space: nowrap; flex-shrink: 0; }
.elist__chips { display: flex; flex-wrap: wrap; gap: 0.4rem; }
.elist__x { background: none; border: 0; padding: 0; margin-left: 0.2rem; cursor: pointer; color: inherit; display: inline-flex; align-items: center; }
</style>
