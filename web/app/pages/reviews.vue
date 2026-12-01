<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/danh-gia', en: '/reviews', zh: '/reviews' } } })

const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="reviews" />
    <section class="page-body">
      <div class="wrap">
        <ReviewSummary :site="site" />
        <ReviewList :reviews="site.reviews" />
      </div>
    </section>
  </div>
</template>
