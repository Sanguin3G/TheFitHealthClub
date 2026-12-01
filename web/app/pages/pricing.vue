<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/bang-gia', en: '/pricing', zh: '/pricing' } } })

const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="pricing" />
    <section class="page-body">
      <div class="wrap">
        <PriceBoards :prices="site.prices" />
      </div>
    </section>
  </div>
</template>
