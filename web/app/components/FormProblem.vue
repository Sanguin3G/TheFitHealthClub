<script setup lang="ts">
import type { FormFailure } from '~/composables/usePublicForm'

// What went wrong with a form, in plain words, and what to do next. No status codes;
// the reference code is only there so the developer can find the error in the logs.
const props = defineProps<{ failure: FormFailure | null, verifyFailed?: boolean, zalo?: string }>()
const { t } = useI18n()

const message = computed(() => {
  const f = props.failure
  if (props.verifyFailed && (!f || f.kind === 'verify')) return t('form.problems.verifyBlocked')
  if (!f) return null
  switch (f.kind) {
    case 'fields': return t('form.problems.fields')
    case 'verify': return t('form.problems.verify')
    case 'tooMany': return t('form.problems.tooMany')
    case 'offline': return t('form.problems.offline')
    case 'tooBig': return t('form.problems.tooBig')
    case 'server': return t('form.problems.server')
  }
  return null
})
</script>

<template>
  <div v-if="message" class="problem" role="alert">
    <Icon name="ph:warning-circle-duotone" class="problem__icon" />
    <div>
      <p>{{ message }}</p>
      <p v-if="failure?.kind === 'server' || failure?.kind === 'tooMany' || verifyFailed" class="problem__next">
        <a v-if="zalo" :href="zalo" target="_blank" rel="noopener">{{ t('form.problems.useZalo') }}</a>
        <span v-if="failure?.kind === 'server'" class="muted"> · {{ t('form.problems.code', { code: failure.code }) }}</span>
      </p>
    </div>
  </div>
</template>

<style scoped>
.problem {
  display: flex; gap: 0.6rem; padding: 0.7rem 0.85rem; font-size: 0.9rem; border-radius: 6px;
  background: color-mix(in srgb, #c0503a 9%, var(--surface)); border: 1px solid color-mix(in srgb, #c0503a 35%, var(--line));
}
.problem__icon { font-size: 1.3rem; color: #c0503a; margin-top: 0.1rem; }
.problem__next { margin-top: 0.25rem; font-size: 0.85rem; }
</style>
