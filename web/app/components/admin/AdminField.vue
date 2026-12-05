<script setup lang="ts">
// A labelled form row: label on top, control, optional hint underneath. Plain and predictable.
defineProps<{ label: string, hint?: string, required?: boolean }>()
</script>

<template>
  <div class="afield">
    <span class="afield__label">{{ label }}<span v-if="required" class="afield__req" aria-hidden="true"> *</span></span>
    <slot />
    <small v-if="hint" class="afield__hint">{{ hint }}</small>
  </div>
</template>

<style scoped>
.afield { display: grid; grid-template-columns: minmax(0, 1fr); gap: 0.35rem; min-width: 0; }
.afield__label { font-size: 0.85rem; font-weight: 600; color: var(--text); }
.afield__req { color: #c0392b; }
.afield__hint { color: var(--muted); font-size: 0.78rem; line-height: 1.4; }
</style>
