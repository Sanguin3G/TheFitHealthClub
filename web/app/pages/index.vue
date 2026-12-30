<script setup lang="ts">
import type { MediaCategory } from '~/types/site'

const { t, locale } = useI18n()
const { data: site } = await useSite()
const localized = useLocalized()
const fmt = useFormat()
const localePath = useLocalePath()

// "Khoảnh khắc" photos (tall shots of the coaches) have their own strip, so the space preview leaves them out.
const spaceGallery = computed(() => (site.value?.gallery ?? []).filter(m => m.category !== 'Moments'))

// One lead photo per area for the home preview.
const leads = computed(() => {
  const seen = new Set<MediaCategory>()
  return spaceGallery.value.filter(m => !seen.has(m.category) && seen.add(m.category)).slice(0, 3)
})

// Browser tab and Google: "The Fit Gym & Pilates – Phòng tập Gym & Pilates riêng tư" (short; editable in admin).
const homeTitle = computed(() => {
  const brand = site.value?.brandName?.trim() || 'The Fit Gym & Pilates'
  return `${brand} – ${localized(site.value?.pageTitle) || t('home.pageTitle')}`
})
useHead({ title: homeTitle, titleTemplate: null })
useSeoMeta({ ogTitle: homeTitle, ogLocale: () => locale.value })

// Structured data for Google's local results. Data is already resolved by the await above.
if (site.value) {
  const s = site.value
  useSchemaOrg([
    // The name Google prints above the address in its results. The short one is its second choice.
    defineWebSite({ name: s.brandName, alternateName: 'The Fit' }),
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

    <section v-if="site.aboutStory || site.aboutPhilosophy" class="section about">
      <div class="wrap about__grid">
        <div>
          <p class="section__label">
            <Icon name="ph:sparkle-duotone" />
            {{ t('home.aboutEyebrow') }}
          </p>
          <h2 class="section__title">
            {{ site.foundedYear ? t('home.aboutTitle', { year: site.foundedYear }) : site.brandName }}
          </h2>
          <p v-if="site.aboutStory" class="about__story">{{ localized(site.aboutStory) }}</p>
        </div>

        <div class="board about__facts">
          <div v-if="site.aboutPhilosophy" class="about__row">
            <span class="group__title"><Icon name="ph:heart-duotone" /> {{ t('home.aboutPhilosophyLabel') }}</span>
            <p>{{ localized(site.aboutPhilosophy) }}</p>
          </div>
          <div v-if="site.facilitiesNote" class="about__row">
            <span class="group__title"><Icon name="ph:barbell-duotone" /> {{ t('home.aboutFacilitiesLabel') }}</span>
            <p>{{ localized(site.facilitiesNote) }}</p>
            <NuxtLink :to="localePath({ name: 'space' })" class="about__more">{{ t('home.more') }} <Icon name="ph:arrow-right" /></NuxtLink>
          </div>
        </div>
      </div>
    </section>

    <MomentsStrip :gallery="site.gallery" home />

    <HomeTeaser page="space" :summary="t('home.spaceSummary', { n: spaceGallery.length })">
      <NuxtLink :to="localePath({ name: 'space' })" class="strip">
        <img v-for="m in leads" :key="m.id" :src="m.url" :alt="localized(m.alt)" loading="lazy" decoding="async">
      </NuxtLink>
    </HomeTeaser>

    <HomeTeaser page="pricing" :summary="t('home.pricingSummary')">
      <ServicePricing :services="site.services" />
    </HomeTeaser>

    <HomeTeaser page="schedule" :summary="t('home.scheduleSummary')">
      <UpcomingClasses :site="site" />
    </HomeTeaser>

    <HomeTeaser page="coaches">
      <CoachList :coaches="site.coaches" compact />
    </HomeTeaser>

    <HomeTeaser v-if="site.socialPosts.length" page="updates" :summary="t('home.updatesSummary')">
      <ul class="board posts">
        <li v-for="p in site.socialPosts.slice(0, 3)" :key="p.id" class="posts__item">
          <span class="posts__meta">
            <Icon :name="`simple-icons:${p.platform.toLowerCase()}`" /> {{ p.platform }} · {{ t(`updates.categories.${p.category}`) }}
          </span>
          <a :href="p.url" target="_blank" rel="noopener" class="posts__title">{{ localized(p.title) }}</a>
        </li>
      </ul>
    </HomeTeaser>

    <HomeTeaser
      v-if="site.reviews.length"
      page="reviews"
      :summary="site.googleRating ? t('hero.rating', { rating: site.googleRating.toFixed(1), count: site.googleReviewCount ?? 0 }) : undefined"
    >
      <ReviewList :reviews="site.reviews" :limit="1" />
    </HomeTeaser>

    <HomeTeaser page="contact">
      <VisitInfo :site="site" directions />
    </HomeTeaser>
  </div>
</template>

<style scoped>
/* Latest posts: a small "network · kind" line above a full-width title, so long titles wrap cleanly on phones. */
.posts { list-style: none; margin: 0; }
.posts__item { display: grid; gap: 0.2rem; padding-block: 0.7rem; border-bottom: 1px solid var(--line); }
.posts__item:last-child { border-bottom: 0; }
.posts__meta { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.8rem; color: var(--muted); }
.posts__title { font-weight: 500; line-height: 1.4; text-decoration: none; display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; }
.posts__title:hover { text-decoration: underline; }
.about__grid { display: grid; gap: 1.5rem 2.5rem; align-items: start; }
.about__story { max-width: 58ch; font-size: 1.05rem; }
.about__facts { display: grid; gap: 1rem; padding-bottom: 1.15rem; }
.about__row { display: grid; gap: 0.3rem; padding-bottom: 0.85rem; border-bottom: 1px solid var(--line); }
.about__row:last-child { padding-bottom: 0; border-bottom: 0; }
.about__more { display: inline-flex; align-items: center; gap: 0.3rem; font-size: 0.9rem; margin-top: 0.25rem; justify-self: start; }
@media (min-width: 900px) { .about__grid { grid-template-columns: 1.15fr 1fr; } }

.strip { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 0.5rem; }
.strip img { width: 100%; height: auto; aspect-ratio: 4 / 3; object-fit: cover; border-radius: 4px; box-shadow: var(--shadow); transition: transform 0.25s ease; }
.strip:hover img { transform: translateY(-2px); }
@media (min-width: 768px) { .strip { gap: 0.75rem; } .strip img { aspect-ratio: 16 / 10; } }
</style>
