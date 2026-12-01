<script setup lang="ts">
const { t } = useI18n()
const localePath = useLocalePath()
const { data: site } = useSite()
const colorMode = useColorMode()
const menuOpen = ref(false)

const links = computed(() => [
  { id: 'space', label: t('nav.space') },
  { id: 'prices', label: t('nav.prices') },
  { id: 'schedule', label: t('nav.schedule') },
  { id: 'coaches', label: t('nav.coaches') },
  { id: 'visit', label: t('nav.visit') },
])

const modes = ['system', 'light', 'dark'] as const
const themeIcons = { system: 'ph:monitor-duotone', light: 'ph:sun-duotone', dark: 'ph:moon-duotone' } as const
const themeIcon = computed(() => themeIcons[colorMode.preference as typeof modes[number]] ?? themeIcons.system)
function cycleTheme() {
  const i = modes.indexOf(colorMode.preference as typeof modes[number])
  colorMode.preference = modes[(i + 1) % modes.length]!
}

watch(menuOpen, open => {
  if (import.meta.client) document.documentElement.style.overflow = open ? 'hidden' : ''
})
</script>

<template>
  <header class="header cove">
    <div class="wrap header__row">
      <NuxtLink :to="localePath('/')" class="header__brand" @click="menuOpen = false">
        <img v-if="site?.logoUrl" :src="site.logoUrl" alt="" width="36" height="36" class="header__logo">
        <span v-else class="header__mark" aria-hidden="true">TF</span>
        <span>{{ site?.brandName ?? 'The Fit' }}</span>
      </NuxtLink>

      <nav class="header__nav" aria-label="Main">
        <a v-for="l in links" :key="l.id" :href="`#${l.id}`">{{ l.label }}</a>
      </nav>

      <div class="header__tools">
        <LangSwitch />
        <ClientOnly>
          <button type="button" class="btn-plain" @click="cycleTheme">
            <Icon :name="themeIcon" /> <span class="header__label">{{ t(`theme.${colorMode.preference}`) }}</span>
          </button>
        </ClientOnly>
        <button type="button" class="btn-plain header__menu" :aria-expanded="menuOpen" @click="menuOpen = !menuOpen">
          <Icon :name="menuOpen ? 'ph:x' : 'ph:list'" /> {{ menuOpen ? t('nav.close') : t('nav.menu') }}
        </button>
      </div>
    </div>

    <nav v-if="menuOpen" class="sheet" aria-label="Mobile">
      <a v-for="l in links" :key="l.id" :href="`#${l.id}`" @click="menuOpen = false">{{ l.label }}</a>
    </nav>
  </header>
</template>

<style scoped>
.header { position: sticky; top: 0; z-index: 20; background: color-mix(in srgb, var(--bg) 92%, transparent); backdrop-filter: blur(8px); }
.header__row { display: flex; align-items: center; gap: 1.5rem; height: 3.5rem; }
.header__brand { display: flex; align-items: center; gap: 0.5rem; text-decoration: none; letter-spacing: 0.12em; font-size: 0.9rem; }
.header__mark {
  display: grid; place-items: center; width: 1.75rem; height: 1.75rem; border-radius: 50%;
  background: var(--brand); color: var(--on-brand); border: 1px solid var(--accent); font-size: 0.65rem; letter-spacing: 0;
}
.header__logo { width: 2.25rem; height: 2.25rem; border-radius: 50%; box-shadow: 0 0 0 1px var(--accent), 0 0 12px -2px var(--glow); }
.header__nav { display: none; gap: 1.5rem; font-size: 0.9rem; }
.header__brand { text-decoration: none; white-space: nowrap; }
.header__tools a, .header__tools button { white-space: nowrap; }
.header__tools button { display: inline-flex; align-items: center; gap: 0.3rem; }
@media (max-width: 479px) {
  .header__row { gap: 0.75rem; }
  .header__logo + span { display: none; } /* the logo already reads "The Fit" */
  .header__tools { gap: 0.5rem; }
  .header__label { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); }
}
.header__nav a { text-decoration: none; color: var(--muted); }
.header__nav a:hover { color: var(--text); text-decoration: underline; text-decoration-color: var(--accent); }
.header__tools { margin-left: auto; display: flex; align-items: center; gap: 0.75rem; font-size: 0.8rem; }
.header__tools a { text-decoration: none; color: var(--muted); }
.header__tools a.active { color: var(--text); font-weight: 600; text-decoration: underline; text-decoration-color: var(--accent); }
.sheet { position: fixed; inset: 3.5rem 0 0; background: var(--bg); display: flex; flex-direction: column; padding: 1rem var(--gutter); }
.sheet a { padding: 1rem 0; border-bottom: 1px solid var(--line); text-decoration: none; font-size: 1.25rem; }
.sheet a::after { content: ' →'; color: var(--accent); }

@media (min-width: 900px) {
  .header__nav { display: flex; }
  .header__menu { display: none; }
}
</style>
