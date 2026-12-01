<script setup lang="ts">
// Small dropdown: a quiet trigger and a panel. Closes on outside click, Esc, or picking an item.
defineProps<{ label: string, align?: 'left' | 'right' }>()

const open = ref(false)
const root = ref<HTMLElement>()
const close = () => { open.value = false }

onClickOutside(root, close)
onKeyStroke('Escape', close)

const route = useRoute()
watch(() => route.fullPath, close)
</script>

<template>
  <div ref="root" class="pop">
    <button
      type="button"
      class="pop__trigger"
      :aria-label="label"
      :title="label"
      aria-haspopup="menu"
      :aria-expanded="open"
      @click="open = !open"
    >
      <slot name="trigger" />
      <Icon name="ph:caret-down" class="pop__caret" />
    </button>
    <Transition name="pop">
      <div v-if="open" class="pop__panel" :class="`pop__panel--${align ?? 'right'}`" role="menu" @click="close">
        <slot />
      </div>
    </Transition>
  </div>
</template>

<style scoped>
.pop { position: relative; }
.pop__trigger {
  display: inline-flex; align-items: center; gap: 0.35rem;
  font: inherit; font-size: 0.85rem; color: var(--muted); cursor: pointer;
  background: none; border: 0; border-radius: 6px; padding: 0.35rem 0.5rem;
  transition: background 0.15s ease, color 0.15s ease;
}
.pop__trigger:hover, .pop__trigger[aria-expanded='true'] { background: var(--bg-alt); color: var(--text); }
.pop__caret { font-size: 0.75em; opacity: 0.7; transition: transform 0.15s ease; }
.pop__trigger[aria-expanded='true'] .pop__caret { transform: rotate(180deg); }

.pop__panel {
  position: absolute; top: calc(100% + 0.4rem); z-index: 40; min-width: 11rem; padding: 0.3rem;
  background: var(--surface); border: 1px solid var(--line); border-top: 2px solid var(--accent);
  border-radius: 4px 4px 8px 8px; box-shadow: var(--shadow);
}
.pop__panel--right { right: 0; }
.pop__panel--left { left: 0; }

.pop-enter-active, .pop-leave-active { transition: opacity 0.14s ease, transform 0.14s ease; }
.pop-enter-from, .pop-leave-to { opacity: 0; transform: translateY(-4px); }
</style>
