<script setup lang="ts">
import type { Day, PriceCategory } from '~/types/site'

const { t, locale } = useI18n()
const { data: site } = await useSite()
const localized = useLocalized()
const links = useContactLinks(site)

const categories: PriceCategory[] = ['Gym', 'PersonalTraining', 'Pilates', 'Stretching']
const days: Day[] = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']

const pricesByCategory = computed(() =>
  categories
    .map(c => ({ category: c, items: site.value?.prices.filter(p => p.category === c) ?? [] }))
    .filter(g => g.items.length))

const scheduleByDay = computed(() =>
  days
    .map(d => ({ day: d, sessions: site.value?.schedule.filter(s => s.day === d) ?? [] }))
    .filter(g => g.sessions.length))

const vnd = new Intl.NumberFormat('vi-VN')
const formatPrice = (value: number | null) => (value == null ? t('prices.contact') : `${vnd.format(value)}₫`)
const hhmm = (time: string | null) => time?.slice(0, 5) ?? ''

// First sentence is the headline, the rest becomes the serif accent line ("Ít người, nhiều chú ý.").
const tagline = computed(() => {
  const text = localized(site.value?.tagline)
  const match = text.match(/^(.+?[.。!?])\s*(.+)$/)
  return match ? { lead: match[1], rest: match[2] } : { lead: text, rest: '' }
})

const ratingText = computed(() =>
  site.value?.googleRating
    ? t('hero.rating', { rating: site.value.googleRating.toFixed(1), count: site.value.googleReviewCount ?? 0 })
    : '')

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
        .map(h => ({ dayOfWeek: h.day, opens: hhmm(h.opens), closes: hhmm(h.closes) })),
      sameAs: [s.socials.facebookUrl, s.socials.tikTokUrl].filter((u): u is string => !!u),
    }),
  ])
}
</script>

<template>
  <div v-if="site && links">
    <p v-if="site.announcement" class="announcement">
      <span class="wrap">{{ localized(site.announcement) }}</span>
    </p>

    <section class="hero">
      <div class="wrap hero__inner">
        <p class="hero__brand">{{ site.brandName }}</p>
        <h1 class="hero__title">
          {{ tagline.lead }}
          <span v-if="tagline.rest" class="serif hero__accent">{{ tagline.rest }}</span>
        </h1>
        <p v-if="ratingText" class="hero__rating"><span class="hero__stars" aria-hidden="true">★★★★★</span> {{ ratingText }}</p>
        <a :href="links.zalo" target="_blank" rel="noopener" class="btn"><Icon name="simple-icons:zalo" size="1.6em" /> {{ t('hero.cta') }}</a>
      </div>
    </section>

    <section id="prices" class="section">
      <div class="wrap">
        <p class="section__label">01</p>
        <h2 class="section__title">{{ t('prices.title') }}</h2>
        <div class="columns">
          <div v-for="group in pricesByCategory" :key="group.category" class="board">
            <h3 class="group__title">{{ t(`prices.${group.category}`) }}</h3>
            <div v-for="item in group.items" :key="item.id" class="leader">
              <span>{{ localized(item.name) }}</span>
              <span class="leader__fill" aria-hidden="true" />
              <span>{{ formatPrice(item.priceVnd) }}</span>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section id="schedule" class="section">
      <div class="wrap">
        <p class="section__label">02</p>
        <h2 class="section__title">{{ t('schedule.title') }}</h2>
        <p v-if="!scheduleByDay.length" class="muted">{{ t('schedule.empty') }}</p>
        <div class="columns">
          <div v-for="group in scheduleByDay" :key="group.day" class="board">
            <h3 class="group__title">{{ t(`days.${group.day}`) }}</h3>
            <div v-for="s in group.sessions" :key="s.id" class="leader">
              <span class="muted time">{{ hhmm(s.startTime) }}</span>
              <span>{{ localized(s.name) }}</span>
              <span class="leader__fill" aria-hidden="true" />
              <span class="muted">{{ t('schedule.capacity', { n: s.capacity }) }}</span>
            </div>
          </div>
        </div>
      </div>
    </section>

    <section v-if="site.coaches.length" id="coaches" class="section">
      <div class="wrap">
        <p class="section__label">03</p>
        <h2 class="section__title">{{ t('coaches.title') }}</h2>
        <article v-for="c in site.coaches" :key="c.id" class="coach">
          <NuxtImg v-if="c.photoUrl" :src="c.photoUrl" :alt="c.name" width="320" height="400" loading="lazy" class="coach__photo" />
          <div>
            <h3>{{ c.name }}</h3>
            <p class="muted">{{ localized(c.role) }}</p>
            <p class="coach__bio">{{ localized(c.bio) }}</p>
          </div>
        </article>
      </div>
    </section>

    <section v-if="site.reviews.length" id="reviews" class="section">
      <div class="wrap">
        <p class="section__label">04</p>
        <h2 class="section__title">{{ t('reviews.title') }}</h2>
        <figure v-for="r in site.reviews" :key="r.id" class="quote">
          <blockquote class="serif" :lang="r.language">“{{ r.text }}”</blockquote>
          <figcaption class="muted">
            {{ r.authorName }} ·
            <a v-if="r.sourceUrl" :href="r.sourceUrl" target="_blank" rel="noopener">{{ t('reviews.on', { source: r.source }) }}</a>
            <span v-else>{{ t('reviews.on', { source: r.source }) }}</span>
          </figcaption>
        </figure>
      </div>
    </section>

    <section id="visit" class="section">
      <div class="wrap columns">
        <div>
          <p class="section__label">05</p>
          <h2 class="section__title">{{ t('visit.title') }}</h2>
          <p class="visit__address"><Icon name="ph:map-pin-duotone" size="1.4em" /> <span>{{ localized(site.address) }}</span></p>
          <p class="visit__links">
            <a :href="links.directions" target="_blank" rel="noopener"><Icon name="ph:navigation-arrow-duotone" /> {{ t('visit.googleMaps') }}</a>
            <a :href="links.appleMaps" target="_blank" rel="noopener"><Icon name="ph:navigation-arrow-duotone" /> {{ t('visit.appleMaps') }}</a>
          </p>
        </div>
        <div class="board">
          <h3 class="group__title"><Icon name="ph:clock-duotone" /> {{ t('visit.hours') }}</h3>
          <div v-for="h in site.openingHours" :key="h.day" class="leader">
            <span>{{ t(`days.${h.day}`) }}</span>
            <span class="leader__fill" aria-hidden="true" />
            <span :class="{ muted: !h.opens }">{{ h.opens ? `${hhmm(h.opens)}–${hhmm(h.closes)}` : t('visit.closed') }}</span>
          </div>
        </div>
      </div>
    </section>
  </div>
</template>

<style scoped>
.announcement { background: var(--brand); color: var(--on-brand); font-size: 0.9rem; padding-block: 0.5rem; }
/* Hero lit like the gym ceiling: warm cove glow from above, fading into the floor. */
.hero {
  position: relative;
  overflow: hidden;
  background:
    radial-gradient(120% 70% at 50% -10%, var(--glow), transparent 60%),
    linear-gradient(180deg, transparent 60%, var(--bg-alt));
}
.hero__inner { padding-block: clamp(3.5rem, 13vw, 8rem); display: grid; gap: 1.25rem; justify-items: start; }
.hero__brand { color: var(--accent); font-size: 0.8rem; letter-spacing: 0.2em; text-transform: uppercase; }
.hero__title { font-size: clamp(2.1rem, 6.5vw, 4rem); max-width: 20ch; letter-spacing: -0.01em; }
.hero__accent { display: block; color: var(--accent); margin-top: 0.15em; letter-spacing: 0; }
.hero__rating { font-size: 0.9rem; color: var(--muted); }
.hero__stars { color: var(--accent); letter-spacing: 0.1em; }
.columns { display: grid; gap: 1.25rem; }
.group__title { font-size: 0.8rem; color: var(--accent); font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; margin-bottom: 0.25rem; }
.quote blockquote { position: relative; padding-left: 1.25rem; border-left: 2px solid var(--accent); }
.time { min-width: 3rem; font-variant-numeric: tabular-nums; }
.coach { display: grid; gap: 1rem; padding-block: 1.5rem; border-bottom: 1px solid var(--line); }
.coach__photo { width: 100%; max-width: 20rem; aspect-ratio: 4 / 5; object-fit: cover; border-radius: 4px; }
.coach__bio { margin-top: 0.5rem; max-width: 60ch; }
.quote { margin: 0 0 2rem; }
.quote blockquote { margin: 0 0 0.5rem; font-size: clamp(1.25rem, 3.5vw, 1.75rem); line-height: 1.4; max-width: 40ch; }
.visit__address { display: flex; gap: 0.5rem; align-items: flex-start; }
.visit__links { display: flex; flex-wrap: wrap; gap: 0.75rem 1.5rem; margin-top: 1rem; }

@media (min-width: 768px) {
  .columns { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 1.5rem 2rem; }
  .coach { grid-template-columns: 20rem 1fr; gap: 2rem; }
}
</style>
