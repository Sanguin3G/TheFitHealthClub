<script setup lang="ts">
import type { Site } from '~/types/site'

const props = defineProps<{ site: Site }>()
const { t } = useI18n()
const localized = useLocalized()
const localePath = useLocalePath()
const ask = useAsk()

// First sentence is the headline; the rest becomes the serif accent line.
const tagline = computed(() => {
  const text = localized(props.site.tagline)
  const match = text.match(/^(.+?[.。!?])\s*(.+)$/)
  return match ? { lead: match[1], rest: match[2] } : { lead: text, rest: '' }
})

const ratingText = computed(() =>
  props.site.googleRating
    ? t('hero.rating', { rating: props.site.googleRating.toFixed(1), count: props.site.googleReviewCount ?? 0 })
    : '')
</script>

<template>
  <section class="hero" :class="{ 'hero--photo': site.heroImageUrl }">
    <img v-if="site.heroImageUrl" :src="site.heroImageUrl" alt="" class="hero__photo" fetchpriority="high" decoding="async">
    <div class="wrap hero__inner">
      <p class="hero__brand">{{ site.brandName }}</p>
      <h1 class="hero__title">
        {{ tagline.lead }}
        <span v-if="tagline.rest" class="serif hero__accent">{{ tagline.rest }}</span>
      </h1>
      <NuxtLink v-if="ratingText" :to="localePath({ name: 'reviews' })" class="hero__rating">
        <span class="hero__stars" aria-hidden="true">★★★★★</span> {{ ratingText }}
      </NuxtLink>
      <div class="hero__actions">
        <button type="button" class="btn" @click="ask.open(t('ask.freeTrialTopic'))">
          <Icon name="ph:chat-circle-dots-duotone" size="1.25em" /> {{ localized(site.ctaText) || t('hero.cta') }}
        </button>
        <NuxtLink :to="localePath({ name: 'pricing' })" class="hero__link">{{ t('hero.secondary') }} <Icon name="ph:arrow-right" /></NuxtLink>
      </div>
    </div>
  </section>
</template>

<style scoped>
.hero {
  position: relative; overflow: hidden; isolation: isolate;
  background: radial-gradient(120% 70% at 50% -10%, var(--glow), transparent 60%), linear-gradient(180deg, transparent 60%, var(--bg-alt));
}
.hero__inner { padding-block: clamp(3.5rem, 13vw, 8rem); display: grid; gap: 1.25rem; justify-items: start; }
.hero__brand { color: var(--accent); font-size: 0.8rem; letter-spacing: 0.2em; text-transform: uppercase; }
.hero__title { font-size: clamp(2.1rem, 6.2vw, 3.9rem); max-width: 22ch; letter-spacing: -0.01em; }
.hero__accent { display: block; color: var(--accent); margin-top: 0.2em; letter-spacing: 0; font-size: 0.72em; }
.hero__rating { font-size: 0.9rem; color: var(--muted); text-decoration: none; }
.hero__rating:hover { text-decoration: underline; }
.hero__stars { color: var(--accent); letter-spacing: 0.1em; }
.hero__actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1.5rem; }
.hero__actions .btn { font: inherit; cursor: pointer; }
.hero__link { display: inline-flex; align-items: center; gap: 0.35rem; }

/* Over the real gym floor: photo darkened toward the text, cove glow on top, fading into the page. */
.hero--photo { color: #f1ece3; min-height: min(72vh, 40rem); display: grid; align-items: end; }
.hero__photo { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; object-position: 35% 30%; z-index: -2; }
.hero--photo::before {
  content: ''; position: absolute; inset: 0; z-index: -1;
  background:
    radial-gradient(120% 60% at 50% -10%, rgb(214 170 98 / 0.25), transparent 60%),
    linear-gradient(90deg, rgb(12 15 13 / 0.88), rgb(12 15 13 / 0.45) 60%, rgb(12 15 13 / 0.2)),
    linear-gradient(180deg, transparent 55%, var(--bg));
}
.hero--photo .hero__brand, .hero--photo .hero__accent, .hero--photo .hero__stars { color: #d0ab70; }
.hero--photo .hero__rating { color: rgb(241 236 227 / 0.85); }
.hero--photo .hero__link { color: #f1ece3; text-decoration-color: #d0ab70; }
@media (min-width: 768px) { .hero--photo { min-height: min(84vh, 44rem); } }
</style>
