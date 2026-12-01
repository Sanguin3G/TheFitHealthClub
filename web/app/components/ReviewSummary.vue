<script setup lang="ts">
import type { Site } from '~/types/site'

// Per-source totals with a link to read every review where it was written.
defineProps<{ site: Site }>()
const { t } = useI18n()
const fmt = useFormat()
</script>

<template>
  <div class="summary">
    <a v-if="site.googleRating" :href="site.googleMapsUrl" target="_blank" rel="noopener" class="summary__source">
      <Icon name="simple-icons:google" size="1.4em" />
      <span>
        <strong>{{ site.googleRating.toFixed(1) }}</strong> <span class="summary__stars" aria-hidden="true">★★★★★</span><br>
        <span class="muted">{{ t('reviews.googleCount', { count: site.googleReviewCount ?? 0 }) }}<template v-if="site.googleRatingUpdatedOn"> · {{ t('reviews.updatedOn', { date: fmt.date(site.googleRatingUpdatedOn, true) }) }}</template></span>
      </span>
      <Icon name="ph:arrow-square-out" class="summary__out" />
    </a>
    <a v-if="site.socials.facebookUrl" :href="site.socials.facebookUrl" target="_blank" rel="noopener" class="summary__source">
      <Icon name="simple-icons:facebook" size="1.4em" />
      <span>Facebook<br><span class="muted">{{ t('reviews.facebook') }}</span></span>
      <Icon name="ph:arrow-square-out" class="summary__out" />
    </a>
  </div>
  <p class="muted summary__note">{{ t('reviews.note') }}</p>
</template>

<style scoped>
.summary { display: flex; flex-wrap: wrap; gap: 1rem; }
.summary__source {
  display: flex; align-items: center; gap: 0.85rem; padding: 0.85rem 1rem; min-width: 15rem;
  text-decoration: none; line-height: 1.35;
  background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent); border-radius: 2px 2px 6px 6px;
  box-shadow: var(--shadow);
}
.summary__source:hover { border-color: var(--accent); }
.summary__stars { color: var(--accent); letter-spacing: 0.1em; font-size: 0.85rem; }
.summary__out { margin-left: auto; color: var(--muted); }
.summary__note { margin: 1rem 0 2rem; font-size: 0.9rem; max-width: 60ch; }
</style>
