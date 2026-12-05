<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/khong-gian', en: '/space', zh: '/space' } } })

const { t } = useI18n()
const localized = useLocalized()
const { data: site } = await useSite()
</script>

<template>
  <div v-if="site">
    <PageIntro page="space" />
    <section class="page-body">
      <div class="wrap stack">
        <aside v-if="site.facilitiesNote" class="board gear">
          <p class="group__title"><Icon name="ph:barbell-duotone" /> {{ t('home.aboutFacilitiesLabel') }}</p>
          <p>{{ localized(site.facilitiesNote) }}</p>
        </aside>
        <GalleryFloors :gallery="site.gallery" />
        <MomentsStrip :gallery="site.gallery" />
      </div>
    </section>
  </div>
</template>

<style scoped>
.stack { display: grid; gap: 1.75rem; }
.gear { padding-bottom: 1rem; }
.gear p:last-child { max-width: 68ch; }
</style>
