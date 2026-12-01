<script setup lang="ts">
// A phone number or email shown masked ("09•• ••• 678") until "Hiện" is pressed; then it's a working tel:/mailto: link.
const props = defineProps<{ value: string | null | undefined }>()
const shown = ref(false)
const isEmail = computed(() => props.value?.includes('@') ?? false)
const href = computed(() => (isEmail.value ? `mailto:${props.value}` : `tel:${props.value?.replace(/[^\d+]/g, '')}`))
</script>

<template>
  <span v-if="value" class="mv">
    <a v-if="shown" :href="href" @click.stop>{{ value }}</a>
    <span v-else class="mv__masked">{{ maskContact(value) }}</span>
    <button type="button" class="mv__btn" :title="shown ? 'Che lại' : 'Hiện đầy đủ'" @click.stop="shown = !shown">
      <Icon :name="shown ? 'ph:eye-slash' : 'ph:eye'" /> {{ shown ? 'Che' : 'Hiện' }}
    </button>
  </span>
</template>

<style scoped>
.mv { display: inline-flex; align-items: center; gap: 0.4rem; }
.mv__masked { font-variant-numeric: tabular-nums; letter-spacing: 0.02em; }
.mv__btn { display: inline-flex; align-items: center; gap: 0.2rem; font: inherit; font-size: 0.78rem; color: var(--muted); background: none; border: 1px solid var(--line); border-radius: 4px; padding: 0 0.35rem; cursor: pointer; }
.mv__btn:hover { color: var(--text); border-color: var(--accent); }
</style>
