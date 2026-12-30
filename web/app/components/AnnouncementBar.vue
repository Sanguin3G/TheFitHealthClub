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
/* Same materials as the page: the header's cove light falling on the wall, closed by a brass line that fades out. */
.notice {
  position: relative; color: var(--text); font-size: 0.9rem;
  background: radial-gradient(55% 130% at 50% 0, var(--glow), transparent 75%), var(--bg);
}
.notice::after {
  content: ''; position: absolute; inset: auto 0 0; height: 1px;
  background: linear-gradient(90deg, transparent 8%, var(--accent), transparent 92%); opacity: 0.55;
}
.notice__row { display: flex; align-items: center; gap: 0.75rem; padding-block: 0.55rem; }
.notice__icon { font-size: 1.2rem; flex-shrink: 0; color: var(--accent); }
.notice__row p { flex: 1; text-wrap: balance; }
@media (min-width: 768px) { .notice__row p { flex: 0 1 auto; } .notice__row { justify-content: center; } .notice__close { margin-left: 0.5rem; } }
.notice__close { color: inherit; background: none; border: 0; padding: 0.2rem; border-radius: 4px; cursor: pointer; font-size: 1rem; }
.notice__close:hover { background: color-mix(in srgb, var(--accent) 18%, transparent); }
</style>
