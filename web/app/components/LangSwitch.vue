<script setup lang="ts">
// Dropdown: compact "flag + VI" button, menu with flag + full name. Plain <details>, works without JS.
const { locale, locales } = useI18n()
const switchLocalePath = useSwitchLocalePath()
const root = ref<HTMLDetailsElement>()

const flags: Record<string, string> = { vi: 'circle-flags:vn', en: 'circle-flags:gb', zh: 'circle-flags:cn' }
const current = computed(() => locales.value.find(l => l.code === locale.value))

function close() { if (root.value) root.value.open = false }

function onOutside(e: MouseEvent) {
  if (root.value?.open && !root.value.contains(e.target as Node)) close()
}
function onKey(e: KeyboardEvent) { if (e.key === 'Escape') close() }

onMounted(() => {
  document.addEventListener('click', onOutside)
  document.addEventListener('keydown', onKey)
})
onBeforeUnmount(() => {
  document.removeEventListener('click', onOutside)
  document.removeEventListener('keydown', onKey)
})
</script>

<template>
  <details ref="root" class="lang">
    <summary class="btn-plain lang__button" :aria-label="current?.name">
      <Icon :name="flags[locale]!" />
      <span>{{ locale.toUpperCase() }}</span>
      <Icon name="ph:caret-down" class="lang__caret" />
    </summary>
    <ul class="lang__menu">
      <li v-for="l in locales" :key="l.code">
        <NuxtLink
          :to="switchLocalePath(l.code)"
          :lang="l.language"
          :aria-current="l.code === locale ? 'true' : undefined"
          @click="close"
        >
          <Icon :name="flags[l.code]!" />
          <span>{{ l.name }}</span>
          <span class="lang__code">{{ l.code.toUpperCase() }}</span>
        </NuxtLink>
      </li>
    </ul>
  </details>
</template>

<style scoped>
.lang { position: relative; }
.lang__button { list-style: none; display: inline-flex; align-items: center; gap: 0.35rem; }
.lang__button::-webkit-details-marker { display: none; }
.lang__caret { opacity: 0.7; transition: transform 0.15s ease; }
.lang[open] .lang__caret { transform: rotate(180deg); }

.lang__menu {
  position: absolute; right: 0; top: calc(100% + 0.4rem); z-index: 30;
  list-style: none; margin: 0; padding: 0.25rem 0; min-width: 11rem;
  background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent);
  border-radius: 2px 2px 6px 6px; box-shadow: var(--shadow);
}
.lang__menu a {
  display: flex; align-items: center; gap: 0.6rem;
  padding: 0.55rem 0.9rem; text-decoration: none; color: var(--text); font-size: 0.9rem;
}
.lang__menu a:hover { background: var(--bg-alt); }
.lang__menu a[aria-current] { font-weight: 600; box-shadow: 3px 0 0 var(--accent) inset; }
.lang__code { margin-left: auto; color: var(--muted); font-size: 0.75rem; }
</style>
