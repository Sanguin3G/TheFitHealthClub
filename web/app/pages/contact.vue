<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/lien-he', en: '/contact', zh: '/contact' } } })

const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="contact" />
    <section class="page-body">
      <div class="wrap">
        <div class="contact-grid">
          <VisitInfo :site="site" stacked />
          <MapEmbed :site="site" />
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.contact-grid { display: grid; gap: 2rem; }
@media (min-width: 1000px) {
  .contact-grid { grid-template-columns: minmax(0, 5fr) minmax(0, 6fr); gap: 3rem; align-items: start; }
  .contact-grid > :last-child { position: sticky; top: 5rem; }
}
</style>
