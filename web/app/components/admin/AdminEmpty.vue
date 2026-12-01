<script setup lang="ts">
// One look for "nothing here yet" across the admin: an icon, what it means, and what to do next.
withDefaults(defineProps<{ icon?: string, title: string, text?: string, tone?: 'neutral' | 'good' }>(), { icon: 'ph:tray-duotone', tone: 'neutral' })
</script>

<template>
  <div class="empty" :class="`empty--${tone}`">
    <Icon :name="icon" class="empty__icon" />
    <div class="empty__body">
      <p class="empty__title">{{ title }}</p>
      <p v-if="text" class="empty__text">{{ text }}</p>
      <div v-if="$slots.default" class="empty__actions"><slot /></div>
    </div>
  </div>
</template>

<style scoped>
.empty {
  display: flex; align-items: flex-start; gap: 0.85rem; padding: 0.9rem 1rem;
  border: 1px dashed var(--line); border-radius: 8px; background: color-mix(in srgb, var(--bg-alt) 55%, transparent);
}
.empty__icon { font-size: 1.6rem; flex-shrink: 0; color: var(--muted); margin-top: 0.05rem; }
.empty--good .empty__icon { color: #2d7a55; }
.empty__body { display: grid; gap: 0.2rem; min-width: 0; }
.empty__title { margin: 0; font-weight: 600; }
.empty__text { margin: 0; font-size: 0.88rem; color: var(--muted); }
.empty__actions { display: flex; flex-wrap: wrap; gap: 0.75rem; margin-top: 0.35rem; font-size: 0.9rem; }
</style>
