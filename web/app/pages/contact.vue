<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/lien-he', en: '/contact', zh: '/contact' } } })

const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="contact" />
    <section class="page-body">
      <div class="wrap">
        <VisitInfo :site="site" />
      </div>
    </section>
  </div>
</template>
