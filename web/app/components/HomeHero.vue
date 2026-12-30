<script setup lang="ts">
import type { HeroFocus, Site } from '~/types/site'
import type { SeasonKey } from '~/types/site'
import type { SeasonTheme } from '~/utils/season'
import zodiac from '~/assets/season/congiap.svg'

const props = defineProps<{ site: Site }>()
const { t } = useI18n()
const localized = useLocalized()
const localePath = useLocalePath()
const ask = useAsk()
const season = useSeason(() => props.site.seasons)
// The owner's own words first, then the built-in greeting.
const greeting = computed(() => {
  const s = season.value
  if (!s || s.look?.showGreeting === false) return null
  const text = (part: 'title' | 'wish') => localized(s.look?.[part]) || (s.greets ? t(`season.${s.key}.${part}`, { ...s.params, animal: s.animal ? t(`zodiac.${s.animal}`) : '' }) : '')
  return text('title') ? { title: text('title'), wish: text('wish') } : null
})
// Icon names stay in a .vue file: the icon bundler doesn't look inside .ts files.
const seasonIcons: Record<SeasonTheme, string> = { tet: 'ph:flower-duotone', women: 'ph:flower-tulip-duotone', men: 'ph:barbell-duotone', noel: 'ph:tree-evergreen-duotone', winter: 'ph:leaf-duotone', newyear: 'ph:sparkle-duotone', national: 'ph:star-duotone', summer: 'ph:sun-duotone' }
const dayIcons: Partial<Record<SeasonKey, string>> = { hungvuong: 'ph:flower-lotus-duotone', april30: 'ph:grains-duotone' }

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

// Cover photos: one photo stays still; two or more crossfade slowly. The text never moves.
const slides = computed(() => (props.site.heroSlides ?? []).filter(s => s.url))
const many = computed(() => slides.value.length > 1)
const seconds = computed(() => Math.min(15, Math.max(4, props.site.heroSlideSeconds || 6)))
const focusPosition: Record<HeroFocus, string> = { left: '35% 30%', center: '50% 30%', right: '65% 30%' }

const current = ref(0)
const loadRest = ref(false) // the first photo loads first; the others follow once the page is up
const paused = ref(false) // pointer on the dots, or keyboard focus inside the hero
const hidden = ref(false)
const reducedMotion = ref(false)
let timer: ReturnType<typeof setTimeout> | undefined

function schedule() {
  clearTimeout(timer)
  if (!many.value || paused.value || hidden.value || reducedMotion.value) return
  timer = setTimeout(() => { current.value = (current.value + 1) % slides.value.length }, seconds.value * 1000)
}
watch([current, paused, hidden, reducedMotion, many, seconds], schedule)
watch(() => slides.value.length, n => { if (current.value >= n) current.value = 0 })

// Keyboard users get a still hero while they tab through it; a mouse click on a dot doesn't stop the show.
const onFocusIn = (e: FocusEvent) => { paused.value = (e.target as HTMLElement).matches(':focus-visible') }
const onVisibility = () => { hidden.value = document.hidden }
onMounted(() => {
  reducedMotion.value = window.matchMedia('(prefers-reduced-motion: reduce)').matches
  document.addEventListener('visibilitychange', onVisibility)
  setTimeout(() => { loadRest.value = true }, 1200)
  schedule()
})
onBeforeUnmount(() => {
  clearTimeout(timer)
  document.removeEventListener('visibilitychange', onVisibility)
})
</script>

<template>
  <section
    class="hero"
    :class="{ 'hero--photo': slides.length, 'hero--still': !many || reducedMotion }"
    :style="{ '--hero-seconds': `${seconds + 2}s` }"
    @focusin="onFocusIn"
    @focusout="paused = false"
  >
    <div v-if="slides.length" class="hero__slides" aria-hidden="true">
      <template v-for="(slide, i) in slides" :key="slide.url">
        <img
          v-if="i === 0 || loadRest"
          :src="slide.url"
          alt=""
          class="hero__photo"
          :class="{ 'is-on': i === current }"
          :style="{ objectPosition: focusPosition[slide.focus] ?? focusPosition.center }"
          :fetchpriority="i === 0 ? 'high' : 'low'"
          :loading="i === 0 ? 'eager' : 'lazy'"
          decoding="async"
        >
      </template>
    </div>
    <SeasonLayer v-if="season" :theme="season.theme" :season="season.key" :falling="season.look?.falling ?? true" :animal="season.animal" />
    <div class="wrap hero__inner">
      <div v-if="season && greeting" class="hero__greeting" :class="`hero__greeting--${season.theme}`">
        <p class="serif hero__wish"><svg v-if="season.animal" class="hero__wish-icon hero__zodiac" viewBox="0 0 32 32" aria-hidden="true"><use :href="`${zodiac}#${season.animal}`" /></svg><Icon v-else :name="dayIcons[season.key] ?? seasonIcons[season.theme]" class="hero__wish-icon" /> {{ greeting.title }}</p>
        <p v-if="greeting.wish" class="hero__wish-more">{{ greeting.wish }}</p>
      </div>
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
      <div v-if="many" class="hero__dots" @pointerenter="paused = true" @pointerleave="paused = false">
        <button
          v-for="(slide, i) in slides"
          :key="slide.url"
          type="button"
          class="hero__dot"
          :class="{ 'is-on': i === current }"
          :aria-label="t('hero.photo', { n: i + 1, total: slides.length })"
          :aria-current="i === current ? 'true' : undefined"
          @click="current = i"
        />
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
/* Holiday greeting: part of the photo, in the slogan's gold serif, with a soft brass line that fades out. */
.hero__greeting { position: relative; padding-bottom: 1rem; margin-bottom: 0.5rem; animation: hero-greet 1.1s ease-out both; }
.hero__greeting::after {
  content: ''; position: absolute; inset: auto 0 0; height: 1px;
  background: linear-gradient(90deg, var(--accent), transparent 85%);
}
.hero__wish { display: flex; align-items: center; gap: 0.6rem; font-size: clamp(1.2rem, 3.4vw, 2.2rem); line-height: 1.25; color: var(--accent); }
.hero--photo .hero__wish { color: #f0d199; text-shadow: 0 0 28px rgb(214 170 98 / 0.45); }
.hero__wish-icon { flex-shrink: 0; font-size: 0.95em; }
.hero__greeting .hero__wish .hero__zodiac { width: 1.35em; height: 1.35em; color: #e8c27a; }
.hero__greeting--tet .hero__wish-icon, .hero__greeting--women .hero__wish-icon { color: #f2a3b5; }
.hero__greeting--national .hero__wish-icon { color: #f0c63c; }
.hero__greeting--noel .hero__wish-icon { color: #8fc0a5; }
.hero__greeting--summer .hero__wish-icon, .hero__greeting--winter .hero__wish-icon { color: #e39a78; }
.hero__greeting--men .hero__wish-icon { color: #8fc0a5; }
.hero__wish-more { margin-top: 0.3rem; font-size: 0.95rem; opacity: 0.85; }
/* Phones: start below the branch in the corner instead of behind it. */
@media (max-width: 767px) { .hero__greeting { margin-top: 2.75rem; } }
@keyframes hero-greet { from { opacity: 0; transform: translateY(0.6rem); } to { opacity: 1; transform: none; } }
.hero__title { font-size: clamp(2.1rem, 6.2vw, 3.9rem); max-width: 22ch; letter-spacing: -0.01em; }
.hero__accent { display: block; color: var(--accent); margin-top: 0.2em; letter-spacing: 0; font-size: 0.72em; }
.hero__rating { font-size: 0.9rem; color: var(--muted); text-decoration: none; }
.hero__rating:hover { text-decoration: underline; }
.hero__stars { color: var(--accent); letter-spacing: 0.1em; }
.hero__actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem 1.5rem; }
.hero__actions .btn { font: inherit; cursor: pointer; }
.hero__link { display: inline-flex; align-items: center; gap: 0.35rem; }

/* Over the real gym photos: darkened toward the text, cove glow on top, fading into the page. */
.hero--photo { color: #f1ece3; min-height: min(72vh, 40rem); display: grid; align-items: end; }
.hero__slides { position: absolute; inset: 0; z-index: -2; }
.hero__photo {
  position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover;
  opacity: 0; transition: opacity 1.4s ease;
}
.hero__photo.is-on { opacity: 1; }
/* A slow push-in while a photo is showing; off for a single photo and for "reduce motion". */
.hero:not(.hero--still) .hero__photo.is-on { animation: hero-drift var(--hero-seconds) linear both; }
@keyframes hero-drift { from { transform: scale(1.06); } to { transform: scale(1); } }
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

/* Small dots only: they say "there's more" without pulling the eye off the headline. */
.hero__dots { display: flex; gap: 0.15rem; margin-top: 0.5rem; margin-left: -0.45rem; }
.hero__dot { width: 1.75rem; height: 1.75rem; padding: 0; border: 0; background: none; cursor: pointer; display: grid; place-items: center; }
.hero__dot::after {
  content: ''; width: 0.45rem; height: 0.45rem; border-radius: 999px;
  background: rgb(241 236 227 / 0.4); transition: width 0.3s ease, background 0.3s ease;
}
.hero__dot.is-on::after { width: 1.2rem; background: #d0ab70; }
.hero__dot:hover::after { background: rgb(241 236 227 / 0.75); }
.hero__dot.is-on:hover::after { background: #d0ab70; }

@media (min-width: 768px) { .hero--photo { min-height: min(84vh, 44rem); } }
@media (prefers-reduced-motion: reduce) { .hero__photo { transition: none; } .hero__greeting { animation: none; } }
</style>
