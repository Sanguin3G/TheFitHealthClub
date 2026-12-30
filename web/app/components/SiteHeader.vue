<script setup lang="ts">
const { t } = useI18n()
const localePath = useLocalePath()
const { data: site } = useSite()
const nav = useNav()
const season = useSeason(() => site.value?.seasons)
const accents = computed(() => (season.value && season.value.look?.accents !== false ? season.value.theme : undefined))
// Links pick up the season's colour (main.css).
useHead({ htmlAttrs: { 'data-season': accents } })
const drawerOpen = ref(false)

const fullBrand = computed(() => site.value?.brandName?.trim() || 'The Fit Gym & Pilates')
const brandParts = computed(() => {
  const m = fullBrand.value.match(/^(the\s+fit)\s+(.+)$/i)
  return m ? { main: m[1]!, sub: m[2]! } : { main: fullBrand.value, sub: '' }
})

// The logo always leads home; already on the home page, it brings you back to the top.
const route = useRoute()
function onBrand() {
  drawerOpen.value = false
  if (route.path === localePath('/')) window.scrollTo({ top: 0, behavior: 'smooth' })
}
</script>

<template>
  <header class="header cove">
    <div class="wrap header__row">
      <NuxtLink :to="localePath('/')" class="header__brand" :aria-label="fullBrand" @click="onBrand">
        <span class="header__badge">
          <img v-if="site?.logoUrl" :src="site.logoUrl" alt="" width="36" height="36" class="header__logo">
          <span v-else class="header__mark" aria-hidden="true">TF</span>
          <SeasonBadge v-if="accents && season" :theme="accents" :season="season.key" />
        </span>
        <span class="header__wordmark">
          <span class="header__name">{{ brandParts.main }}</span>
          <span v-if="brandParts.sub" class="header__sub">{{ brandParts.sub }}</span>
        </span>
      </NuxtLink>

      <nav class="header__nav" :aria-label="t('nav.main')">
        <NuxtLink v-for="item in nav" :key="item.name" :to="item.to" class="header__link">
          <Icon :name="item.icon" />
          <span>{{ item.label }}</span>
        </NuxtLink>
      </nav>

      <div class="header__tools">
        <LangSwitch />
        <ThemeSwitch />
        <button
          type="button"
          class="header__menu"
          :aria-expanded="drawerOpen"
          aria-controls="site-drawer"
          @click="drawerOpen = true"
        >
          <Icon name="ph:list" />
          <span>{{ t('nav.menu') }}</span>
        </button>
      </div>
    </div>
  </header>
  <MobileDrawer v-model:open="drawerOpen" />
</template>

<style scoped>
.header {
  position: sticky; top: 0; z-index: 20;
  background: color-mix(in srgb, var(--bg) 90%, transparent);
  backdrop-filter: blur(10px);
  view-transition-name: site-header;
}
.header__row { display: flex; align-items: center; gap: 0.85rem; height: 4rem; max-width: 78rem; }

.header__brand { display: flex; align-items: center; gap: 0.55rem; flex-shrink: 0; text-decoration: none; white-space: nowrap; }
.header__badge { position: relative; flex-shrink: 0; }
.header__logo { width: 2.25rem; height: 2.25rem; border-radius: 50%; box-shadow: 0 0 0 1px var(--accent), 0 0 12px -2px var(--glow); }
.header__mark {
  display: grid; place-items: center; width: 2.25rem; height: 2.25rem; border-radius: 50%;
  background: var(--brand); color: var(--on-brand); border: 1px solid var(--accent); font-size: 0.7rem; font-weight: 700;
}
.header__wordmark { display: flex; flex-direction: column; line-height: 1.08; gap: 0.08rem; }
.header__name { font-size: 0.94rem; font-weight: 700; letter-spacing: 0.05em; color: var(--text); }
.header__sub { font-size: 0.64rem; font-weight: 600; letter-spacing: 0.13em; text-transform: uppercase; color: var(--accent); }

.header__nav { display: none; gap: 0.1rem; margin-inline: auto; min-width: 0; }
.header__link {
  position: relative; display: inline-flex; align-items: center; gap: 0.32rem;
  padding: 0.4rem 0.5rem; border-radius: 6px;
  color: var(--muted); text-decoration: none; font-size: 0.86rem; white-space: nowrap;
  transition: color 0.15s ease, background 0.15s ease;
}
.header__link:hover { color: var(--text); background: var(--bg-alt); }
.header__link.router-link-exact-active { color: var(--text); }
.header__link.router-link-exact-active::after {
  content: ''; position: absolute; inset: auto 0.5rem -0.2rem; height: 2px; border-radius: 2px;
  background: var(--accent); box-shadow: 0 0 10px var(--glow);
}
/* In season the line itself is drawn as something fitting (main.css). */
:global(html[data-season] .header__link.router-link-exact-active::after) { inset: auto 0.5rem calc(-0.2rem - 4px); height: 10px; border-radius: 0; background: var(--season-line); box-shadow: none; }

.header__tools { margin-left: auto; display: flex; align-items: center; gap: 0.25rem; flex-shrink: 0; }
.header__menu {
  display: inline-flex; align-items: center; gap: 0.4rem; margin-left: 0.25rem;
  font: inherit; font-size: 0.85rem; color: var(--text); cursor: pointer;
  background: var(--surface); border: 1px solid var(--line); border-radius: 6px; padding: 0.4rem 0.7rem;
}
.header__menu:hover { background: var(--bg-alt); }

@media (max-width: 479px) {
  .header__row { gap: 0.45rem; }
  .header__brand { gap: 0.45rem; }
  .header__logo { width: 2rem; height: 2rem; }
  .header__name { font-size: 0.88rem; }
  .header__sub { font-size: 0.58rem; letter-spacing: 0.09em; }
  .header__tools { gap: 0.1rem; }
  .header__menu { padding: 0.35rem 0.55rem; font-size: 0.82rem; margin-left: 0.1rem; gap: 0.3rem; }
}
@media (max-width: 349px) {
  .header__sub { display: none; }
}
@media (min-width: 1120px) {
  .header__nav { display: flex; }
  .header__tools { margin-left: 0; }
  .header__menu { display: none; }
}
</style>
