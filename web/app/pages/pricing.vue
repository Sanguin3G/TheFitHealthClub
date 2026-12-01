<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/bang-gia', en: '/pricing', zh: '/pricing' } } })

const { t } = useI18n()
const localized = useLocalized()
const { data: site } = await useSite()
const links = useContactLinks(site)
const ask = useAsk()

// FAQ as structured data, so search results can show the answers.
useSchemaOrg(computed(() => site.value?.faqs.length
  ? [defineWebPage({ '@type': 'FAQPage' }), ...site.value.faqs.map(f => defineQuestion({ name: localized(f.question), acceptedAnswer: localized(f.answer) }))]
  : []))
</script>

<template>
  <div v-if="site">
    <PageIntro page="pricing" />
    <section class="page-body">
      <div class="wrap stack">
        <PricingGuide :services="site.services.filter(s => s.plans.length)" :goals="site.goals" />

        <ServicePricing :services="site.services" />

        <aside class="trial cove">
          <div>
            <h2 class="trial__title">{{ t('pricing.trialTitle') }}</h2>
            <p class="muted">{{ t('pricing.trialText') }}</p>
          </div>
          <div class="trial__actions">
            <button type="button" class="btn" @click="ask.open()"><Icon name="ph:chat-circle-text-duotone" /> {{ t('pricing.askBar') }}</button>
            <a v-if="links" :href="links.call" class="btn-plain trial__call"><Icon name="ph:phone-duotone" /> {{ site.phone }}</a>
          </div>
        </aside>

        <section v-if="site.faqs.length">
          <h2 class="faq-title">{{ t('pricing.faqTitle') }}</h2>
          <FaqList :faqs="site.faqs" />
        </section>
      </div>
    </section>
    <AskDialog />
  </div>
</template>

<style scoped>
.stack { display: grid; gap: clamp(3rem, 7vw, 4.5rem); }
.trial { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 1rem 2rem; padding-block: 1.5rem; border-top: 1px solid var(--line); }
.trial__title { font-size: 1.35rem; margin-bottom: 0.25rem; }
.trial__actions { display: flex; flex-wrap: wrap; gap: 0.6rem; align-items: center; }
.trial__call { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.9rem; padding: 0.6rem 0.9rem; text-decoration: none; }
.faq-title { font-size: clamp(1.4rem, 3.5vw, 1.9rem); margin-bottom: 1rem; }
</style>
