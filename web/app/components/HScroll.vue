<script setup lang="ts">
// A sideways-scrolling strip that shows it can scroll: the edge fades where more is hidden, a small arrow
// sits on that edge (tap to move), and optionally a thin bar shows where you are. Phones hide real
// scrollbars until you touch them, so these cues are drawn by the page itself.
// `inner` is the class for the scrolling element (its flex layout lives in the parent's styles via :deep).
const props = withDefaults(defineProps<{ inner?: string, bar?: boolean, role?: string, label?: string }>(), { bar: false })
const { t } = useI18n()
const el = ref<HTMLElement>()
const left = ref(false)
const right = ref(false)
const thumb = ref({ w: 0, x: 0 })

function update() {
  const e = el.value
  if (!e) return
  const max = e.scrollWidth - e.clientWidth
  left.value = e.scrollLeft > 2
  right.value = e.scrollLeft < max - 2
  thumb.value = max > 2 ? { w: (e.clientWidth / e.scrollWidth) * 100, x: (e.scrollLeft / e.scrollWidth) * 100 } : { w: 0, x: 0 }
}
const nudge = (dir: 1 | -1) => el.value?.scrollBy({ left: dir * el.value.clientWidth * 0.7, behavior: 'smooth' })

/** Scrolls the strip (never the page) so this child sits in view, centred when possible. */
function reveal(child?: HTMLElement | null) {
  const e = el.value
  if (!e || !child) return
  e.scrollTo({ left: child.offsetLeft - (e.clientWidth - child.offsetWidth) / 2, behavior: 'smooth' })
}

useResizeObserver(el, update)
onMounted(() => nextTick(update))
defineExpose({ reveal, update })
</script>

<template>
  <div class="hs" :class="{ 'hs--l': left, 'hs--r': right, 'hs--bar': bar && thumb.w }">
    <div ref="el" class="hs__scroll" :class="props.inner" :role="role" :aria-label="label" @scroll.passive="update">
      <slot />
    </div>
    <button v-if="left" type="button" class="hs__arrow hs__arrow--l" tabindex="-1" :aria-label="t('scroll.left')" @click="nudge(-1)">
      <Icon name="ph:caret-left-bold" />
    </button>
    <button v-if="right" type="button" class="hs__arrow hs__arrow--r" tabindex="-1" :aria-label="t('scroll.right')" @click="nudge(1)">
      <Icon name="ph:caret-right-bold" />
    </button>
    <div v-if="bar && thumb.w" class="hs__track" aria-hidden="true">
      <i :style="{ width: `${thumb.w}%`, transform: `translateX(${(thumb.x / thumb.w) * 100}%)` }" />
    </div>
  </div>
</template>

<style scoped>
.hs { position: relative; min-width: 0; }
.hs__scroll { position: relative; overflow-x: auto; scrollbar-width: none; -webkit-overflow-scrolling: touch; }
.hs__scroll::-webkit-scrollbar { display: none; }
.hs--r .hs__scroll { mask-image: linear-gradient(to right, #000 calc(100% - 3rem), transparent); }
.hs--l .hs__scroll { mask-image: linear-gradient(to left, #000 calc(100% - 3rem), transparent); }
.hs--l.hs--r .hs__scroll { mask-image: linear-gradient(to right, transparent, #000 3rem, #000 calc(100% - 3rem), transparent); }

.hs__arrow {
  position: absolute; top: 50%; transform: translateY(-50%); z-index: 2;
  width: 1.75rem; height: 1.75rem; display: grid; place-items: center; padding: 0; cursor: pointer;
  border-radius: 50%; border: 1px solid var(--line); background: var(--surface); color: var(--text);
  box-shadow: 0 2px 6px rgb(0 0 0 / 0.15); font-size: 0.8rem;
}
.hs--bar .hs__arrow { top: calc(50% - 4px); }
.hs__arrow--l { left: 0; }
.hs__arrow--r { right: 0; }

.hs__track { height: 3px; margin-top: 4px; border-radius: 999px; background: var(--line); overflow: hidden; }
.hs__track i { display: block; height: 100%; border-radius: 999px; background: var(--accent); transition: transform 0.08s linear; }
</style>
