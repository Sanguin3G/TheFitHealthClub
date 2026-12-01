<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/danh-gia', en: '/reviews', zh: '/reviews' } } })

const { t } = useI18n()
const { data: site } = await useSite()
const writing = ref(false)
</script>

<template>
  <div v-if="site">
    <PageIntro page="reviews" />
    <section class="page-body">
      <div class="wrap">
        <ReviewSummary :site="site" />
        <div class="write">
          <button type="button" class="btn" @click="writing = true"><Icon name="ph:pencil-simple-line-duotone" /> {{ t('reviews.write') }}</button>
          <span class="muted">{{ t('reviews.writeHint') }}</span>
        </div>
        <ReviewList :reviews="site.reviews" />
        <ReviewDialog v-model="writing" />
      </div>
    </section>
  </div>
</template>

<style scoped>
.write { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1rem; margin-bottom: 2rem; }
.write .muted { font-size: 0.88rem; }
</style>
