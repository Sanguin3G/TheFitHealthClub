<script setup lang="ts">
import type { Review } from '~/types/site'

const props = defineProps<{ reviews: Review[], limit?: number }>()
const { t } = useI18n()
const shown = computed(() => props.reviews.slice(0, props.limit ?? 99))

const sourceIcon: Record<string, string> = {
  Google: 'simple-icons:google', Facebook: 'simple-icons:facebook', Zalo: 'simple-icons:zalo',
  Website: 'ph:globe-duotone', InPerson: 'ph:handshake-duotone',
}
</script>

<template>
  <div class="reviews">
    <figure v-for="r in shown" :key="r.id" class="quote">
      <p class="quote__stars" :aria-label="`${r.rating}/5`">{{ '★'.repeat(r.rating) }}</p>
      <blockquote class="serif" :lang="r.language">“{{ r.text }}”</blockquote>
      <figcaption class="muted">
        <span>{{ r.authorName }}</span>
        <span aria-hidden="true">·</span>
        <component :is="r.sourceUrl ? 'a' : 'span'" :href="r.sourceUrl ?? undefined" target="_blank" rel="noopener" class="quote__source">
          <Icon :name="sourceIcon[r.source] ?? 'ph:chat-circle-duotone'" />{{ t('reviews.on', { source: r.source }) }}
        </component>
      </figcaption>
    </figure>
  </div>
</template>

<style scoped>
.reviews { display: grid; gap: 2rem; }
.quote { margin: 0; }
.quote__stars { color: var(--accent); letter-spacing: 0.15em; font-size: 0.85rem; }
.quote blockquote {
  margin: 0.4rem 0 0.6rem; padding-left: 1.25rem; border-left: 2px solid var(--accent);
  font-size: clamp(1.25rem, 3.5vw, 1.75rem); line-height: 1.4; max-width: 40ch;
}
.quote figcaption { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; font-size: 0.9rem; }
.quote__source { display: inline-flex; align-items: center; gap: 0.35rem; }
</style>
