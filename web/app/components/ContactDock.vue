<script setup lang="ts">
// Non-intrusive contact: on phones a slim bar that appears after the hero and hides while
// scrolling down; on desktop a small button that opens a short list. No auto-popups.
const { t } = useI18n()
const { data: site } = useSite()
const links = useContactLinks(site)
// On the pricing page the third button asks about a plan instead of giving directions.
const route = useRoute()
const baseName = useRouteBaseName()
const onPricing = computed(() => baseName(route) === 'pricing')
const ask = useAsk()

const visible = ref(false)
const open = ref(false)

onMounted(() => {
  let lastY = window.scrollY
  let ticking = false
  const update = () => {
    const y = window.scrollY
    const pastHero = y > window.innerHeight * 0.6
    visible.value = pastHero && (y < lastY || y + window.innerHeight >= document.body.scrollHeight - 4)
    if (!pastHero) open.value = false
    lastY = y
    ticking = false
  }
  const onScroll = () => {
    if (!ticking) { ticking = true; requestAnimationFrame(update) }
  }
  window.addEventListener('scroll', onScroll, { passive: true })
  onBeforeUnmount(() => window.removeEventListener('scroll', onScroll))
})
</script>

<template>
  <div v-if="links" class="dock" :class="{ 'dock--visible': visible }">
    <nav class="dock__bar" :aria-label="t('contact.label')">
      <a :href="links.zalo" target="_blank" rel="noopener" class="dock__primary"><Icon name="simple-icons:zalo" size="1.5em" /> {{ t('contact.zalo') }}</a>
      <a :href="links.call"><Icon name="ph:phone-duotone" /> {{ t('contact.call') }}</a>
      <button v-if="onPricing" type="button" @click="ask.open()"><Icon name="ph:chat-circle-text-duotone" /> {{ t('pricing.askBar') }}</button>
      <a v-else :href="links.directions" target="_blank" rel="noopener"><Icon name="ph:map-pin-duotone" /> {{ t('contact.directions') }}</a>
    </nav>

    <div class="dock__desktop">
      <ul v-if="open" class="dock__list">
        <li><a :href="links.zalo" target="_blank" rel="noopener"><Icon name="simple-icons:zalo" size="1.5em" /> {{ t('contact.zalo') }}</a></li>
        <li v-if="links.messenger"><a :href="links.messenger" target="_blank" rel="noopener"><Icon name="simple-icons:messenger" /> {{ t('contact.messenger') }}</a></li>
        <li><a :href="links.call"><Icon name="ph:phone-duotone" /> {{ t('contact.call') }} · {{ site?.phone }}</a></li>
        <li v-if="links.tiktok"><a :href="links.tiktok" target="_blank" rel="noopener"><Icon name="simple-icons:tiktok" /> {{ t('contact.tiktok') }}</a></li>
      </ul>
      <button type="button" class="dock__toggle" :aria-expanded="open" @click="open = !open">
        <Icon :name="open ? 'ph:x' : 'ph:chat-circle-dots-duotone'" /> {{ open ? t('nav.close') : t('contact.label') }}
      </button>
    </div>
  </div>
</template>

<style scoped>
.dock { position: fixed; z-index: 15; inset: auto 0 0; transform: translateY(100%); transition: transform 0.25s ease; }
.dock--visible { transform: none; }

.dock__bar {
  display: flex; background: var(--surface); border-top: 1px solid var(--line);
  box-shadow: 0 -8px 24px -12px rgb(0 0 0 / 0.35); padding-bottom: env(safe-area-inset-bottom);
}
.dock__bar a, .dock__bar button { flex: 1; font: inherit; color: inherit; background: none; border: 0; cursor: pointer; text-align: center; padding: 0.85rem 0; text-decoration: none; font-size: 0.9rem; }
.dock__bar > * + * { border-left: 1px solid var(--line); }
.dock__primary { background: linear-gradient(180deg, var(--brand-hi), var(--brand)); color: var(--on-brand); }

.dock__desktop { display: none; }

@media (min-width: 768px) {
  .dock { inset: auto 1.5rem 1.5rem auto; transform: none; }
  .dock__bar { display: none; }
  .dock__desktop { display: flex; flex-direction: column; align-items: flex-end; gap: 0.5rem; }
  .dock__toggle {
    font: inherit; font-size: 0.85rem; cursor: pointer;
    background: linear-gradient(180deg, var(--brand-hi), var(--brand)); color: var(--on-brand);
    border: 1px solid color-mix(in srgb, var(--brand) 70%, black); border-radius: 999px; padding: 0.6rem 1.1rem;
    box-shadow: 0 1px 0 rgb(255 255 255 / 0.18) inset, 0 8px 20px -8px var(--glow);
  }
  .dock__toggle:active { transform: translateY(1px); }
  .dock__list {
    list-style: none; margin: 0; padding: 0.25rem 0; min-width: 14rem;
    background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent); border-radius: 2px 2px 6px 6px;
    box-shadow: var(--shadow);
  }
  .dock__list a { display: block; padding: 0.6rem 1rem; text-decoration: none; font-size: 0.9rem; }
  .dock__list a:hover { background: var(--bg-alt); }
}

@media (prefers-reduced-motion: reduce) { .dock { transition: none; } }
</style>
