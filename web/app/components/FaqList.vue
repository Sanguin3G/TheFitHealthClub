<script setup lang="ts">
import type { Faq } from '~/types/site'

// Plain <details>: works without JS, one tap to open, readable by search engines.
defineProps<{ faqs: Faq[] }>()
const localized = useLocalized()
</script>

<template>
  <div class="faq">
    <details v-for="f in faqs" :key="f.id" class="faq__item">
      <summary>{{ localized(f.question) }} <Icon name="ph:caret-down" class="faq__caret" /></summary>
      <p>{{ localized(f.answer) }}</p>
    </details>
  </div>
</template>

<style scoped>
.faq { border-top: 1px solid var(--line); }
.faq__item { border-bottom: 1px solid var(--line); }
.faq__item summary {
  display: flex; justify-content: space-between; align-items: center; gap: 1rem;
  padding: 0.95rem 0.25rem; cursor: pointer; font-weight: 500; list-style: none;
}
.faq__item summary::-webkit-details-marker { display: none; }
.faq__item summary:hover { color: var(--accent); }
.faq__caret { transition: transform 0.2s ease; color: var(--muted); }
.faq__item[open] .faq__caret { transform: rotate(180deg); }
.faq__item p { padding: 0 0.25rem 1rem; max-width: 65ch; color: var(--muted); }
</style>
