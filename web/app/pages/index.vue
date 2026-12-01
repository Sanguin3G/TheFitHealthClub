<script setup lang="ts">
import type { Day, MediaCategory, PriceCategory } from '~/types/site'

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

// Gym floor (dark), then Pilates (light), then shared spaces.
const galleryOrder: MediaCategory[] = ['Gym', 'Pilates', 'Space', 'Team']
const galleryGroups = computed(() =>
  galleryOrder
    .map(c => ({ category: c, items: site.value?.gallery.filter(m => m.category === c) ?? [] }))
    .filter(g => g.items.length))
const expanded = reactive<Partial<Record<MediaCategory, boolean>>>({})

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

    <section class="hero" :class="{ 'hero--photo': site.heroImageUrl }">
      <img
        v-if="site.heroImageUrl"
        :src="site.heroImageUrl"
        alt=""
        class="hero__photo"
        fetchpriority="high"
        decoding="async"
      >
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

    <section v-if="site.gallery.length" id="space" class="section">
      <div class="wrap">
        <p class="section__label">01</p>
        <h2 class="section__title">{{ t('gallery.title') }}</h2>
        <div v-for="group in galleryGroups" :key="group.category" class="floor" :class="`floor--${group.category.toLowerCase()}`">
          <h3 class="group__title">{{ t(`gallery.${group.category}`) }}</h3>
          <div class="floor__grid" :class="{ 'floor__grid--single': group.items.length === 1 }">
            <figure v-for="(m, i) in group.items.slice(0, 3)" :key="m.id" class="shot" :class="{ 'shot--lead': i === 0 }">
              <img :src="m.url" :alt="localized(m.alt)" :width="m.width" :height="m.height" loading="lazy" decoding="async">
              <figcaption class="muted">{{ localized(m.alt) }}</figcaption>
            </figure>
          </div>
          <template v-if="group.items.length > 3">
            <div v-if="expanded[group.category]" class="floor__more">
              <figure v-for="m in group.items.slice(3)" :key="m.id" class="shot">
                <img :src="m.url" :alt="localized(m.alt)" :width="m.width" :height="m.height" loading="lazy" decoding="async">
                <figcaption class="muted">{{ localized(m.alt) }}</figcaption>
              </figure>
            </div>
            <button
              type="button"
              class="btn-plain floor__toggle"
              :aria-expanded="!!expanded[group.category]"
              @click="expanded[group.category] = !expanded[group.category]"
            >
              <Icon :name="expanded[group.category] ? 'ph:caret-up' : 'ph:images-duotone'" />
              {{ expanded[group.category] ? t('gallery.less') : t('gallery.all', { n: group.items.length }) }}
            </button>
          </template>
        </div>
      </div>
    </section>

    <section id="prices" class="section">
      <div class="wrap">
        <p class="section__label">02</p>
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
        <p class="section__label">03</p>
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
        <p class="section__label">04</p>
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
        <p class="section__label">05</p>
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
          <p class="section__label">06</p>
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

/* Hero over the real gym floor: photo, darkened toward the text, cove glow on top, fading into the page. */
.hero--photo { color: #f1ece3; min-height: min(72vh, 40rem); display: grid; align-items: end; }
.hero__photo { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; object-position: 35% 30%; z-index: -2; }
@media (min-width: 768px) { .hero--photo { min-height: min(88vh, 46rem); } }
.hero--photo::before {
  content: ''; position: absolute; inset: 0; z-index: -1;
  background:
    radial-gradient(120% 60% at 50% -10%, rgb(214 170 98 / 0.25), transparent 60%),
    linear-gradient(90deg, rgb(12 15 13 / 0.88), rgb(12 15 13 / 0.45) 60%, rgb(12 15 13 / 0.2)),
    linear-gradient(180deg, transparent 55%, var(--bg));
}
.hero--photo .hero__brand, .hero--photo .hero__accent, .hero--photo .hero__stars { color: #d0ab70; }
.hero--photo .hero__rating { color: rgb(241 236 227 / 0.8); }
.hero { isolation: isolate; }

/* "Two floors, two moods": the gym band is always dark, the Pilates band always light. */
.floor { margin-inline: calc(var(--gutter) * -1); padding: 1.5rem var(--gutter) 1.75rem; border-radius: var(--radius); }
.floor + .floor { margin-top: 1.5rem; }
.floor--gym {
  --text: #ece8e0; --muted: #a39f96; --accent: #d0ab70; --line: #2c3330;
  background: radial-gradient(100% 40% at 50% 0, rgb(214 170 98 / 0.16), transparent 70%), #121614;
  color: var(--text);
}
.floor--pilates {
  --text: #1b1f1c; --muted: #5f5c55; --accent: #8a6a3f; --line: #d4cdbf;
  background: linear-gradient(180deg, #f6f2ea, #ece6da);
  color: var(--text);
}
.floor__grid { display: grid; gap: 0.75rem; grid-template-columns: repeat(2, minmax(0, 1fr)); }
.shot { margin: 0; display: flex; flex-direction: column; min-height: 0; }
.shot img {
  width: 100%; height: auto; aspect-ratio: 4 / 3; object-fit: cover; border-radius: 4px;
  box-shadow: 0 1px 2px rgb(0 0 0 / 0.25), 0 10px 24px -14px rgb(0 0 0 / 0.6);
}
.shot figcaption { font-size: 0.8rem; margin-top: 0.4rem; }
.shot--lead { grid-column: 1 / -1; }
.shot--lead img { aspect-ratio: 16 / 10; }
.floor__more { display: grid; gap: 0.75rem; grid-template-columns: repeat(2, minmax(0, 1fr)); margin-top: 0.75rem; }
.floor__more .shot img { height: auto; aspect-ratio: 4 / 3; }
.floor__toggle { margin-top: 1rem; font-size: 0.85rem; padding: 0.45rem 0.85rem; display: inline-flex; align-items: center; gap: 0.4rem; }
.floor--gym .floor__toggle { background: #1c221f; color: #ece8e0; border-color: #2c3330; border-bottom-color: #0b0d0c; box-shadow: 0 1px 0 rgb(255 255 255 / 0.06) inset; }

@media (min-width: 768px) {
  .columns { grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 1.5rem 2rem; }
  .coach { grid-template-columns: 20rem 1fr; gap: 2rem; }
  .floor { margin-inline: 0; padding: 2rem; }
  /* Lead photo on the left spanning two rows; the rest stack on the right. */
  .floor__grid { grid-template-columns: 2fr 1fr; grid-auto-rows: 15rem; }
  .floor__grid--single { grid-template-columns: 1fr; grid-auto-rows: 26rem; }
  .shot img { flex: 1; min-height: 0; height: 100%; aspect-ratio: auto; }
  .shot--lead { grid-column: 1; grid-row: span 2; }
  .floor__grid--single .shot--lead { grid-row: span 1; }
  .shot:nth-child(2):last-child { grid-row: span 2; }
  .floor__more { grid-template-columns: repeat(3, minmax(0, 1fr)); }
  .floor__more .shot img { flex: none; height: auto; aspect-ratio: 4 / 3; }
}
</style>
