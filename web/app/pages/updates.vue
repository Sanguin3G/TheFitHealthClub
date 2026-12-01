<script setup lang="ts">
import type { SocialCategory, SocialPlatform } from '~/types/site'

definePageMeta({ i18n: { paths: { vi: '/tin-tuc', en: '/updates', zh: '/updates' } } })

const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()
const { data: site } = await useSite()
const today = vnToday()

const posts = computed(() => site.value?.socialPosts ?? [])
const hasEvents = computed(() => posts.value.some(p => p.isEvent))
const upcomingEvents = computed(() =>
  posts.value.filter(p => p.isEvent && (!p.eventDate || (p.eventEndDate ?? p.eventDate) >= today)))

const categories: SocialCategory[] = ['Info', 'Transformation', 'ShortVideo', 'Studio']
const activeCat = ref<'all' | 'events' | SocialCategory>('all')
const activePlat = ref<'all' | SocialPlatform>('all')

const platforms = computed(() => {
  const seen = new Set<SocialPlatform>()
  for (const p of posts.value) seen.add(p.platform)
  return [...seen]
})

const filtered = computed(() => posts.value.filter((p) => {
  if (activeCat.value === 'events' && !p.isEvent) return false
  if (activeCat.value !== 'all' && activeCat.value !== 'events' && p.category !== activeCat.value) return false
  if (activePlat.value !== 'all' && p.platform !== activePlat.value) return false
  return true
}))
</script>

<template>
  <div v-if="site">
    <PageIntro page="updates" />
    <section class="page-body">
      <div class="wrap stack">
        <!-- Optional upcoming events highlight (only when an owner-tagged event is upcoming) -->
        <aside v-if="upcomingEvents.length" class="board events">
          <h2 class="group__title"><Icon name="ph:calendar-star-duotone" /> {{ t('updates.upcomingEvents') }}</h2>
          <div v-for="ev in upcomingEvents" :key="ev.id" class="leader">
            <span v-if="ev.eventDate" class="muted ev__date">
              {{ fmt.date(ev.eventDate) }}<template v-if="ev.eventEndDate">–{{ fmt.date(ev.eventEndDate) }}</template>
            </span>
            <a :href="ev.url" target="_blank" rel="noopener">{{ localized(ev.title) }}</a>
            <span class="leader__fill" aria-hidden="true" />
            <span class="muted">{{ ev.platform }}</span>
          </div>
        </aside>

        <!-- Category & platform filters -->
        <div class="filters">
          <div class="tabs" role="tablist" :aria-label="t('nav.updates')">
            <button type="button" role="tab" :aria-selected="activeCat === 'all'" @click="activeCat = 'all'">
              {{ t('updates.all') }}
            </button>
            <button v-for="c in categories" :key="c" type="button" role="tab" :aria-selected="activeCat === c" @click="activeCat = c">
              {{ t(`updates.categories.${c}`) }}
            </button>
            <button v-if="hasEvents" type="button" role="tab" :aria-selected="activeCat === 'events'" @click="activeCat = 'events'">
              <Icon name="ph:calendar-star-duotone" /> {{ t('updates.events') }}
            </button>
          </div>

          <label v-if="platforms.length > 1" class="plat">
            <select v-model="activePlat" aria-label="Platform">
              <option value="all">{{ t('schedule.all') }}</option>
              <option v-for="pl in platforms" :key="pl" :value="pl">{{ pl }}</option>
            </select>
          </label>
        </div>

        <p v-if="!filtered.length" class="muted">{{ t('updates.empty') }}</p>
        <div v-else class="board feed">
          <SocialRow v-for="p in filtered" :key="p.id" :post="p" />
        </div>

        <aside v-if="site.socials.facebookUrl || site.socials.tikTokUrl || site.socials.instagramUrl" class="follow">
          <span class="muted">{{ t('updates.followUs') }}:</span>
          <a v-if="site.socials.facebookUrl" :href="site.socials.facebookUrl" target="_blank" rel="noopener"><Icon name="simple-icons:facebook" /> Facebook</a>
          <a v-if="site.socials.tikTokUrl" :href="site.socials.tikTokUrl" target="_blank" rel="noopener"><Icon name="simple-icons:tiktok" /> TikTok</a>
          <a v-if="site.socials.instagramUrl" :href="site.socials.instagramUrl" target="_blank" rel="noopener"><Icon name="simple-icons:instagram" /> Instagram</a>
        </aside>
      </div>
    </section>
  </div>
</template>

<style scoped>
.stack { display: grid; gap: 1.5rem; }
.events .ev__date { font-variant-numeric: tabular-nums; white-space: nowrap; }

.filters { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem 1.5rem; border-bottom: 1px solid var(--line); }
.tabs { display: flex; flex-wrap: wrap; gap: 0.2rem; }
.tabs button {
  display: inline-flex; align-items: center; gap: 0.35rem; font: inherit; font-size: 0.92rem;
  color: var(--muted); background: none; border: 0; border-bottom: 2px solid transparent;
  padding: 0.55rem 0.75rem; cursor: pointer; margin-bottom: -1px;
}
.tabs button:hover { color: var(--text); }
.tabs button[aria-selected='true'] { color: var(--text); border-bottom-color: var(--accent); font-weight: 600; }

.plat select {
  font: inherit; font-size: 0.88rem; color: var(--text); background: var(--surface);
  border: 1px solid var(--line); border-radius: 6px; padding: 0.35rem 0.65rem; margin-bottom: 0.35rem;
}

.feed { padding-block: 0.25rem; }
.follow { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1.25rem; font-size: 0.92rem; padding-top: 0.5rem; }
.follow a { display: inline-flex; align-items: center; gap: 0.35rem; }
</style>
