<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/lich-tap', en: '/schedule', zh: '/schedule' } } })

const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="schedule" />
    <section class="page-body">
      <div class="wrap">
        <WeekSchedule :site="site" />
      </div>
    </section>
  </div>
</template>
