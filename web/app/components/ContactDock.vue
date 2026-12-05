<script setup lang="ts">
// Non-intrusive contact: a small "Liên hệ" bubble in the corner that opens a short list.
// Same on phones and computers; on phones it only appears once the visitor scrolls past the hero
// (the hero already has its own button). No auto-popups.
const { t } = useI18n()
const { data: site } = useSite()
const links = useContactLinks(site)
// On the pricing page the list also offers to ask about a plan.
const route = useRoute()
const baseName = useRouteBaseName()
const onPricing = computed(() => baseName(route) === 'pricing')
const ask = useAsk()

const pastHero = ref(false)
const open = ref(false)
const root = ref<HTMLElement>()

function askAboutPlan() {
  open.value = false
  ask.open()
}

watch(() => route.fullPath, () => { open.value = false })

onMounted(() => {
  let ticking = false
  const update = () => {
    pastHero.value = window.scrollY > window.innerHeight * 0.6
    ticking = false
  }
  const onScroll = () => {
    if (!ticking) { ticking = true; requestAnimationFrame(update) }
  }
  // Tap anywhere else or press Esc to close the list.
  const onPointer = (e: PointerEvent) => {
    if (open.value && root.value && !root.value.contains(e.target as Node)) open.value = false
  }
  const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') open.value = false }
  update()
  window.addEventListener('scroll', onScroll, { passive: true })
  document.addEventListener('pointerdown', onPointer)
  document.addEventListener('keydown', onKey)
  onBeforeUnmount(() => {
    window.removeEventListener('scroll', onScroll)
    document.removeEventListener('pointerdown', onPointer)
    document.removeEventListener('keydown', onKey)
  })
})
</script>

<template>
  <div v-if="links" ref="root" class="dock" :class="{ 'dock--visible': pastHero || open }">
    <Transition name="dock-list">
      <ul v-if="open" id="contact-dock-list" class="dock__list">
        <li><a :href="links.zalo" target="_blank" rel="noopener"><Icon name="simple-icons:zalo" size="1.5em" /> {{ t('contact.zalo') }}</a></li>
        <li v-if="links.messenger"><a :href="links.messenger" target="_blank" rel="noopener"><Icon name="simple-icons:messenger" /> {{ t('contact.messenger') }}</a></li>
        <li><a :href="links.call"><Icon name="ph:phone-duotone" /> {{ t('contact.call') }} · {{ site?.phone }}</a></li>
        <li v-if="onPricing"><button type="button" @click="askAboutPlan"><Icon name="ph:chat-circle-text-duotone" /> {{ t('pricing.askBar') }}</button></li>
        <li><a :href="links.directions" target="_blank" rel="noopener"><Icon name="ph:map-pin-duotone" /> {{ t('contact.directions') }}</a></li>
        <li v-if="links.tiktok"><a :href="links.tiktok" target="_blank" rel="noopener"><Icon name="simple-icons:tiktok" /> {{ t('contact.tiktok') }}</a></li>
      </ul>
    </Transition>
    <button type="button" class="dock__toggle" :aria-expanded="open" aria-controls="contact-dock-list" @click="open = !open">
      <Icon :name="open ? 'ph:x' : 'ph:chat-circle-dots-duotone'" size="1.2em" /> {{ open ? t('nav.close') : t('contact.label') }}
    </button>
  </div>
</template>

<style scoped>
.dock {
  position: fixed; z-index: 15;
  right: 1rem; bottom: calc(1rem + env(safe-area-inset-bottom));
  display: flex; flex-direction: column; align-items: flex-end; gap: 0.5rem;
  opacity: 0; transform: translateY(0.75rem) scale(0.96); pointer-events: none;
  transition: opacity 0.2s ease, transform 0.2s ease;
}
.dock--visible { opacity: 1; transform: none; pointer-events: auto; }

.dock__toggle {
  display: inline-flex; align-items: center; gap: 0.4rem;
  font: inherit; font-size: 0.85rem; cursor: pointer;
  background: linear-gradient(180deg, var(--brand-hi), var(--brand)); color: var(--on-brand);
  border: 1px solid color-mix(in srgb, var(--brand) 70%, black); border-radius: 999px; padding: 0.6rem 1.05rem;
  box-shadow: 0 1px 0 rgb(255 255 255 / 0.18) inset, 0 8px 20px -8px var(--glow), 0 6px 16px -6px rgb(0 0 0 / 0.45);
}
.dock__toggle:active { transform: translateY(1px); }

.dock__list {
  list-style: none; margin: 0; padding: 0.25rem 0;
  min-width: 14rem; max-width: calc(100vw - 2rem);
  background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent); border-radius: 2px 2px 6px 6px;
  box-shadow: var(--shadow); transform-origin: bottom right;
}
.dock__list a, .dock__list button {
  display: flex; align-items: center; gap: 0.6rem; width: 100%;
  padding: 0.75rem 1rem; text-decoration: none; font: inherit; font-size: 0.92rem;
  color: inherit; background: none; border: 0; cursor: pointer; text-align: left;
}
.dock__list a:hover, .dock__list button:hover { background: var(--bg-alt); }

.dock-list-enter-active, .dock-list-leave-active { transition: opacity 0.15s ease, transform 0.15s ease; }
.dock-list-enter-from, .dock-list-leave-to { opacity: 0; transform: translateY(0.4rem) scale(0.98); }

@media (min-width: 768px) {
  /* On computers the bubble is always there; the corner is out of the way. */
  .dock { right: 1.5rem; bottom: 1.5rem; opacity: 1; transform: none; pointer-events: auto; }
  .dock__list a, .dock__list button { padding: 0.6rem 1rem; font-size: 0.9rem; }
}

@media (prefers-reduced-motion: reduce) {
  .dock, .dock-list-enter-active, .dock-list-leave-active { transition: none; }
}
</style>
