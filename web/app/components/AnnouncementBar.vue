<script setup lang="ts">
// Owner's short notice (holiday, promo). The API only sends it inside its date window.
// Dismissing hides that exact text for the rest of the browser session.
const { t } = useI18n()
const { data: site } = useSite()
const localized = useLocalized()
const text = computed(() => localized(site.value?.announcement))
const dismissed = useSessionStorage<string>('thefit-announcement-dismissed', '')
</script>

<template>
  <ClientOnly>
    <div v-if="text && dismissed !== text" class="notice" role="status">
      <div class="wrap notice__row">
        <Icon name="ph:megaphone-simple-duotone" class="notice__icon" />
        <p>{{ text }}</p>
        <button type="button" class="notice__close" :aria-label="t('nav.close')" @click="dismissed = text">
          <Icon name="ph:x" />
        </button>
      </div>
    </div>
  </ClientOnly>
</template>

<style scoped>
.notice { background: linear-gradient(180deg, var(--brand-hi), var(--brand)); color: var(--on-brand); font-size: 0.9rem; }
.notice__row { display: flex; align-items: center; gap: 0.75rem; padding-block: 0.55rem; }
.notice__icon { font-size: 1.2rem; flex-shrink: 0; }
.notice__row p { flex: 1; }
.notice__close { color: inherit; background: none; border: 0; padding: 0.2rem; border-radius: 4px; cursor: pointer; font-size: 1rem; }
.notice__close:hover { background: rgb(255 255 255 / 0.12); }
</style>
