<script setup lang="ts">
// Native <dialog> frame for visitor forms: Esc, backdrop click and the X button all close it.
const props = defineProps<{ open: boolean, title: string }>()
const emit = defineEmits<{ close: [], opened: [] }>()
const { t } = useI18n()
const dialog = ref<HTMLDialogElement>()
let pressedOutside = false

watch(() => props.open, async (open) => {
  if (open) { dialog.value?.showModal(); await nextTick(); emit('opened') }
  else dialog.value?.close()
})

function isOutside(e: PointerEvent) {
  const d = dialog.value
  if (!d) return false
  const r = d.getBoundingClientRect()
  return e.clientX < r.left || e.clientX > r.right || e.clientY < r.top || e.clientY > r.bottom
}

// Require both press and release outside so text-selection drags never dismiss by accident.
function onPointerDown(e: PointerEvent) {
  if (dialog.value && 'closedBy' in HTMLDialogElement.prototype) return
  pressedOutside = isOutside(e)
}
function onPointerUp(e: PointerEvent) {
  if (dialog.value && 'closedBy' in HTMLDialogElement.prototype) return
  if (pressedOutside && isOutside(e)) emit('close')
  pressedOutside = false
}
</script>

<template>
  <dialog ref="dialog" class="sd" closedby="any" :aria-label="title" @close="emit('close')" @pointerdown="onPointerDown" @pointerup="onPointerUp">
    <div class="sd__body">
      <header class="sd__head">
        <h2>{{ title }}</h2>
        <button type="button" class="sd__x" :aria-label="t('ask.close')" @click="emit('close')"><Icon name="ph:x" /></button>
      </header>
      <slot />
    </div>
  </dialog>
</template>

<style scoped>
.sd {
  width: min(30rem, calc(100vw - 2rem)); max-height: calc(100dvh - 2rem); padding: 0; color: var(--text);
  background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent); border-radius: 2px 2px 10px 10px;
  box-shadow: 0 24px 60px -20px rgb(0 0 0 / 0.5);
}
.sd[open] { animation: sd-in 0.22s cubic-bezier(0.2, 0.8, 0.2, 1); }
.sd:modal { overscroll-behavior: contain; }
.sd::backdrop { background: rgb(10 12 11 / 0.55); backdrop-filter: blur(2px); overflow: hidden; overscroll-behavior: contain; }
@keyframes sd-in { from { opacity: 0; transform: translateY(12px) scale(0.98); } }
.sd__body { padding: 1.25rem 1.25rem 1rem; }
.sd__head { display: flex; align-items: center; justify-content: space-between; margin-bottom: 0.5rem; }
.sd__head h2 { font-size: 1.3rem; }
.sd__x { font: inherit; font-size: 1.2rem; background: none; border: 0; color: var(--muted); cursor: pointer; padding: 0.3rem; border-radius: 4px; }
.sd__x:hover { color: var(--text); background: var(--bg-alt); }
</style>

<style>
/* Shared inside every SiteDialog form. */
.sd-form { display: grid; gap: 0.85rem; }
.sd-form__check:empty { display: none; }
.sd-form__actions { display: flex; align-items: center; gap: 1rem; flex-wrap: wrap; }
.sd-form__note { font-size: 0.8rem; }
.sd-done { display: grid; justify-items: center; gap: 0.75rem; text-align: center; padding: 1rem 0 0.5rem; }
.sd-done > .iconify { font-size: 2.6rem; color: var(--accent); }
.spin { animation: sd-spin 1s linear infinite; }
@keyframes sd-spin { to { transform: rotate(360deg); } }
</style>
