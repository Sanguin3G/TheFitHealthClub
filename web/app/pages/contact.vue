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
          <VisitInfo :site="site" />
          <MapEmbed :site="site" />
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.contact-grid { display: grid; gap: 2.5rem; }
</style>
