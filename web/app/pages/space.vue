<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/khong-gian', en: '/space', zh: '/space' } } })

const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="space" />
    <section class="page-body">
      <div class="wrap">
        <GalleryFloors :gallery="site.gallery" />
      </div>
    </section>
  </div>
</template>
