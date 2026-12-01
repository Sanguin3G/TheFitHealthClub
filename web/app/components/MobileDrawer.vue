<script setup lang="ts">
// Phone/tablet navigation: slides in from the right over a dimmed backdrop.
// Closes on backdrop click, Esc, the close button, or after navigating. The page underneath stays scrollable.
const open = defineModel<boolean>('open', { required: true })

const { t } = useI18n()
const nav = useNav()
const localePath = useLocalePath()
const { data: site } = useSite()
const links = useContactLinks(site)
const panel = ref<HTMLElement>()

const close = () => { open.value = false }
onKeyStroke('Escape', close)

const route = useRoute()
watch(() => route.fullPath, close)

watch(open, async (isOpen) => {
  if (!isOpen) return
  await nextTick()
  panel.value?.querySelector<HTMLElement>('a')?.focus()
})
</script>

<template>
  <Teleport to="body">
    <Transition name="drawer">
      <div v-if="open" class="drawer" @click.self="close">
        <aside id="site-drawer" ref="panel" class="drawer__panel" :aria-label="t('nav.menu')">
          <div class="drawer__head">
            <span class="drawer__title">{{ t('nav.menu') }}</span>
            <button type="button" class="drawer__close" :aria-label="t('nav.close')" @click="close">
              <Icon name="ph:x" />
            </button>
          </div>

          <nav class="drawer__nav">
            <NuxtLink :to="localePath('/')" class="drawer__link">
              <Icon name="ph:house-duotone" /><span>{{ t('nav.home') }}</span>
              <Icon name="ph:caret-right" class="drawer__chev" />
            </NuxtLink>
            <NuxtLink v-for="item in nav" :key="item.name" :to="item.to" class="drawer__link">
              <Icon :name="item.icon" /><span>{{ item.label }}</span>
              <Icon name="ph:caret-right" class="drawer__chev" />
            </NuxtLink>
          </nav>

          <div v-if="links" class="drawer__contact">
            <p class="drawer__label">{{ t('contact.quick') }}</p>
            <a :href="links.zalo" target="_blank" rel="noopener"><Icon name="simple-icons:zalo" size="1.5em" /><span>{{ t('contact.zalo') }}</span></a>
            <a :href="links.call"><Icon name="ph:phone-duotone" /><span>{{ site?.phone }}</span></a>
            <a :href="links.directions" target="_blank" rel="noopener"><Icon name="ph:navigation-arrow-duotone" /><span>{{ t('contact.directions') }}</span></a>
          </div>
        </aside>
      </div>
    </Transition>
  </Teleport>
</template>

<style scoped>
.drawer { position: fixed; inset: 0; z-index: 50; background: rgb(8 10 9 / 0.5); }
.drawer__panel {
  position: absolute; inset: 0 0 0 auto; width: min(22rem, 86vw);
  display: flex; flex-direction: column; overflow-y: auto; overscroll-behavior: contain;
  background: var(--surface); border-left: 1px solid var(--line);
  box-shadow: -20px 0 40px -20px rgb(0 0 0 / 0.5);
  padding-bottom: env(safe-area-inset-bottom);
}
.drawer__panel::before {
  content: ''; position: absolute; inset: 0 auto 0 0; width: 2px;
  background: linear-gradient(180deg, transparent, var(--accent) 20%, var(--accent) 80%, transparent);
  box-shadow: 0 0 16px 1px var(--glow);
}
.drawer__head { display: flex; align-items: center; justify-content: space-between; padding: 1rem 1.25rem; border-bottom: 1px solid var(--line); }
.drawer__title { font-size: 0.75rem; letter-spacing: 0.14em; text-transform: uppercase; color: var(--accent); }
.drawer__close { font-size: 1.25rem; color: var(--text); background: none; border: 0; padding: 0.25rem; border-radius: 6px; cursor: pointer; }
.drawer__close:hover { background: var(--bg-alt); }

.drawer__nav { display: flex; flex-direction: column; padding: 0.5rem; }
.drawer__link {
  display: flex; align-items: center; gap: 0.85rem; padding: 0.85rem 0.75rem; border-radius: 6px;
  text-decoration: none; font-size: 1.05rem; color: var(--text);
}
.drawer__link > :first-child { font-size: 1.35rem; }
.drawer__link:hover { background: var(--bg-alt); }
.drawer__link.router-link-exact-active { background: var(--bg-alt); box-shadow: 3px 0 0 var(--accent) inset; }
.drawer__chev { margin-left: auto; color: var(--muted); font-size: 0.9rem !important; }

.drawer__contact { margin-top: auto; padding: 1rem 1.25rem 1.25rem; border-top: 1px solid var(--line); display: grid; gap: 0.25rem; }
.drawer__label { font-size: 0.75rem; color: var(--muted); margin-bottom: 0.25rem; }
.drawer__contact a { display: flex; align-items: center; gap: 0.75rem; padding: 0.55rem 0; text-decoration: none; }

.drawer-enter-active, .drawer-leave-active { transition: background 0.25s ease; }
.drawer-enter-active .drawer__panel, .drawer-leave-active .drawer__panel { transition: transform 0.28s cubic-bezier(0.2, 0.8, 0.2, 1); }
.drawer-enter-from, .drawer-leave-to { background: transparent; }
.drawer-enter-from .drawer__panel, .drawer-leave-to .drawer__panel { transform: translateX(100%); }
@media (prefers-reduced-motion: reduce) {
  .drawer-enter-active .drawer__panel, .drawer-leave-active .drawer__panel { transition: none; }
}
</style>
