<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/lien-he', en: '/contact', zh: '/contact' } } })

const { t } = useI18n()
const { data: site } = await useSite()
const ask = useAsk()
</script>

<template>
  <div v-if="site">
    <PageIntro page="contact" />
    <section class="page-body">
      <div class="wrap stack">
        <aside class="board trial-bar">
          <div>
            <h2>{{ t('ask.title') }}</h2>
            <p class="muted">{{ t('ask.lead') }}</p>
          </div>
          <button type="button" class="btn" @click="ask.open(t('ask.freeTrialTopic'))">
            <Icon name="ph:chat-circle-dots-duotone" /> {{ t('hero.cta') }}
          </button>
        </aside>

        <div class="contact-grid">
          <VisitInfo :site="site" stacked />
          <MapEmbed :site="site" />
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.stack { display: grid; gap: 2rem; }
.trial-bar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 1rem 2rem; padding-bottom: 1.25rem; }
.trial-bar h2 { font-size: 1.2rem; margin-bottom: 0.2rem; }
.trial-bar .btn { font: inherit; cursor: pointer; }
.contact-grid { display: grid; gap: 2rem; }
@media (min-width: 1000px) {
  .contact-grid { grid-template-columns: minmax(0, 5fr) minmax(0, 6fr); gap: 3rem; align-items: start; }
  .contact-grid > :last-child { position: sticky; top: 5rem; }
}
</style>
