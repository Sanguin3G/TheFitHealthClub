<script setup lang="ts">
import type { MediaCategory } from '~/types/site'

const { t, locale } = useI18n()
const { data: site } = await useSite()
const localized = useLocalized()
const fmt = useFormat()
const localePath = useLocalePath()

// One lead photo per area for the home preview.
const leads = computed(() => {
  const seen = new Set<MediaCategory>()
  return (site.value?.gallery ?? []).filter(m => !seen.has(m.category) && seen.add(m.category)).slice(0, 3)
})

useSeoMeta({ title: () => localized(site.value?.tagline), ogLocale: () => locale.value })

// Structured data for Google's local results. Data is already resolved by the await above.
if (site.value) {
  const s = site.value
  useSchemaOrg([
    defineLocalBusiness({
      '@type': 'SportsActivityLocation',
      name: s.brandName,
      telephone: s.phone,
      address: { streetAddress: s.address.vi, addressLocality: 'Hạ Long', addressRegion: 'Quảng Ninh', addressCountry: 'VN' },
      geo: { latitude: s.latitude, longitude: s.longitude },
      openingHoursSpecification: s.openingHours
        .filter(h => h.opens && h.closes)
        .map(h => ({ dayOfWeek: h.day, opens: fmt.hhmm(h.opens), closes: fmt.hhmm(h.closes) })),
      sameAs: [s.socials.facebookUrl, s.socials.tikTokUrl].filter((u): u is string => !!u),
    }),
  ])
}
</script>

<template>
  <div v-if="site">
    <HomeHero :site="site" />

    <HomeTeaser page="space" :summary="t('home.spaceSummary', { n: site.gallery.length })">
      <NuxtLink :to="localePath({ name: 'space' })" class="strip">
        <img v-for="m in leads" :key="m.id" :src="m.url" :alt="localized(m.alt)" loading="lazy" decoding="async">
      </NuxtLink>
    </HomeTeaser>

    <HomeTeaser page="pricing" :summary="t('home.pricingSummary')">
      <PriceBoards :prices="site.prices" :limit="1" />
    </HomeTeaser>

    <HomeTeaser page="schedule" :summary="t('home.scheduleSummary')">
      <ScheduleWeek :schedule="site.schedule" :limit="3" />
    </HomeTeaser>

    <HomeTeaser page="coaches">
      <CoachList :coaches="site.coaches" compact />
    </HomeTeaser>

    <HomeTeaser
      v-if="site.reviews.length"
      page="reviews"
      :summary="site.googleRating ? t('hero.rating', { rating: site.googleRating.toFixed(1), count: site.googleReviewCount ?? 0 }) : undefined"
    >
      <ReviewList :reviews="site.reviews" :limit="1" />
    </HomeTeaser>

    <HomeTeaser page="contact">
      <VisitInfo :site="site" />
    </HomeTeaser>
  </div>
</template>

<style scoped>
.strip { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 0.5rem; }
.strip img { width: 100%; height: auto; aspect-ratio: 4 / 3; object-fit: cover; border-radius: 4px; box-shadow: var(--shadow); transition: transform 0.25s ease; }
.strip:hover img { transform: translateY(-2px); }
@media (min-width: 768px) { .strip { gap: 0.75rem; } .strip img { aspect-ratio: 16 / 10; } }
</style>
