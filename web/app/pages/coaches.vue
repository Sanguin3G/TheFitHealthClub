<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/huan-luyen-vien', en: '/coaches', zh: '/coaches' } } })

const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="coaches" />
    <section class="page-body">
      <div class="wrap stack">
        <CoachList :coaches="site.coaches" :class-types="site.classTypes" />
        <MomentsStrip :gallery="site.gallery" />
      </div>
    </section>
  </div>
</template>

<style scoped>
.stack { display: grid; gap: 2.5rem; }
</style>
