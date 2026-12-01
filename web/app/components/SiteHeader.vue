<script setup lang="ts">
const { t } = useI18n()
const localePath = useLocalePath()
const { data: site } = useSite()
const nav = useNav()
const drawerOpen = ref(false)
</script>

<template>
  <header class="header cove">
    <div class="wrap header__row">
      <NuxtLink :to="localePath('/')" class="header__brand">
        <img v-if="site?.logoUrl" :src="site.logoUrl" alt="" width="36" height="36" class="header__logo">
        <span v-else class="header__mark" aria-hidden="true">TF</span>
        <span class="header__name">{{ site?.brandName ?? 'The Fit' }}</span>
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
.header__row { display: flex; align-items: center; gap: 1.5rem; height: 3.75rem; }

.header__brand { display: flex; align-items: center; gap: 0.6rem; text-decoration: none; white-space: nowrap; letter-spacing: 0.1em; font-size: 0.9rem; }
.header__logo { width: 2.25rem; height: 2.25rem; border-radius: 50%; box-shadow: 0 0 0 1px var(--accent), 0 0 12px -2px var(--glow); }
.header__mark {
  display: grid; place-items: center; width: 2.25rem; height: 2.25rem; border-radius: 50%;
  background: var(--brand); color: var(--on-brand); border: 1px solid var(--accent); font-size: 0.7rem; letter-spacing: 0;
}

.header__nav { display: none; gap: 0.25rem; margin-inline: auto; }
.header__link {
  position: relative; display: inline-flex; align-items: center; gap: 0.4rem;
  padding: 0.45rem 0.65rem; border-radius: 6px;
  color: var(--muted); text-decoration: none; font-size: 0.9rem; white-space: nowrap;
  transition: color 0.15s ease, background 0.15s ease;
}
.header__link:hover { color: var(--text); background: var(--bg-alt); }
.header__link.router-link-exact-active { color: var(--text); }
.header__link.router-link-exact-active::after {
  content: ''; position: absolute; inset: auto 0.65rem -0.2rem; height: 2px; border-radius: 2px;
  background: var(--accent); box-shadow: 0 0 10px var(--glow);
}

.header__tools { margin-left: auto; display: flex; align-items: center; gap: 0.25rem; }
.header__menu {
  display: inline-flex; align-items: center; gap: 0.4rem; margin-left: 0.25rem;
  font: inherit; font-size: 0.85rem; color: var(--text); cursor: pointer;
  background: var(--surface); border: 1px solid var(--line); border-radius: 6px; padding: 0.4rem 0.7rem;
}
.header__menu:hover { background: var(--bg-alt); }

@media (max-width: 479px) {
  .header__name { display: none; } /* the logo already reads "The Fit" */
}
@media (min-width: 1100px) {
  .header__nav { display: flex; }
  .header__tools { margin-left: 0; }
  .header__menu { display: none; }
}
</style>
