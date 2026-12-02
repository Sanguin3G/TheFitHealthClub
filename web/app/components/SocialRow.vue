<script setup lang="ts">
import type { SocialPlatform, SocialPost } from '~/types/site'
import { FB_POST_MIN, resolveSocialEmbed } from '~/utils/socialEmbed'

// Editorial social item: scannable summary first; official iframe loads only after clicking "Watch here".
const props = defineProps<{ post: SocialPost }>()
const { t, locale } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const expanded = ref(false)
const body = ref<HTMLElement>()
const width = ref(500)
const embed = computed(() => resolveSocialEmbed(props.post.url, width.value))

// Measure the space when opening, so the embed fits phones and desktops alike.
function toggle() {
  if (!expanded.value && body.value) width.value = body.value.clientWidth
  expanded.value = !expanded.value
}

// Facebook posts go through Facebook's own script, which sizes each one to its real height (text, photos and
// the like/comment bar). If that script can't load (blocked by an ad blocker, say) a plain frame is the fallback.
const isFbPost = computed(() => props.post.platform === 'Facebook' && embed.value?.aspect === 'post')
const fbState = ref<'loading' | 'ready' | 'failed'>('loading')
const fbBox = ref<HTMLElement>()
const fbInner = ref<HTMLElement>()
const fbHeight = ref(0)
// Facebook won't draw a post narrower than 350px: on narrow phones draw it at 350px and scale it down to fit.
const fbWidth = computed(() => Math.round(Math.min(Math.max(width.value, FB_POST_MIN), 560)))
const fbScale = computed(() => (width.value < FB_POST_MIN ? width.value / FB_POST_MIN : 1))
useResizeObserver(fbInner, ([entry]) => { fbHeight.value = entry?.target.scrollHeight ?? 0 })

watch(expanded, async (open) => {
  if (!open || !isFbPost.value) return
  fbState.value = 'loading'
  await nextTick()
  if (!fbBox.value) return
  try {
    await renderFacebookEmbeds(fbBox.value, locale.value)
    fbState.value = fbInner.value?.querySelector('iframe') ? 'ready' : 'failed'
  }
  catch { fbState.value = 'failed' }
})

// The fallback frame for a Facebook post: it can't know the post's height, so it gets a tall box.
const fbPostHeight = 640
const scaledStyle = computed(() => (isFbPost.value && fbScale.value < 1
  ? { width: `${FB_POST_MIN}px`, height: `${fbPostHeight}px`, transform: `scale(${fbScale.value})`, transformOrigin: 'top left', maxWidth: 'none' }
  : undefined))

// Instagram tells the page how tall its post is; grow the frame to fit instead of cutting it off.
const frame = ref<HTMLIFrameElement>()
const igHeight = ref<number | null>(null)
function onMessage(e: MessageEvent) {
  if (e.origin !== 'https://www.instagram.com' || e.source !== frame.value?.contentWindow) return
  try {
    const data = typeof e.data === 'string' ? JSON.parse(e.data) : e.data
    if (data?.type === 'MEASURE' && data.details?.height) igHeight.value = Math.ceil(data.details.height)
  }
  catch { /* not Instagram's message */ }
}
onMounted(() => window.addEventListener('message', onMessage))
onBeforeUnmount(() => window.removeEventListener('message', onMessage))
const thumb = computed(() => props.post.thumbnailUrl || embed.value?.autoThumb || null)

const platformMeta: Record<SocialPlatform, { label: string, icon: string }> = {
  Facebook: { label: 'Facebook', icon: 'simple-icons:facebook' },
  TikTok: { label: 'TikTok', icon: 'simple-icons:tiktok' },
  Instagram: { label: 'Instagram', icon: 'simple-icons:instagram' },
  YouTube: { label: 'YouTube', icon: 'simple-icons:youtube' },
  Other: { label: 'Link', icon: 'ph:link-duotone' },
}

const eventLabel = computed(() => {
  if (!props.post.isEvent) return null
  if (!props.post.eventDate) return t('updates.events')
  const start = fmt.date(props.post.eventDate)
  return props.post.eventEndDate ? `${start}–${fmt.date(props.post.eventEndDate)}` : start
})
</script>

<template>
  <article class="srow" :class="{ 'srow--pinned': post.isPinned }">
    <div v-if="thumb && !expanded" class="srow__media">
      <img :src="thumb" :alt="localized(post.title)" loading="lazy" decoding="async">
      <span v-if="post.category === 'ShortVideo'" class="srow__play" aria-hidden="true"><Icon name="ph:play-fill" /></span>
    </div>

    <div ref="body" class="srow__body">
      <header class="srow__meta">
        <span class="srow__plat"><Icon :name="platformMeta[post.platform].icon" /> {{ platformMeta[post.platform].label }}</span>
        <span class="srow__cat">{{ t(`updates.categories.${post.category}`) }}</span>
        <span v-if="eventLabel" class="srow__event"><Icon name="ph:calendar-star-duotone" /> {{ eventLabel }}</span>
        <span v-if="post.isPinned" class="srow__pin"><Icon name="ph:push-pin-duotone" /> {{ t('updates.pinned') }}</span>
        <time v-if="post.publishedOn" :datetime="post.publishedOn" class="muted srow__date">{{ fmt.date(post.publishedOn, true) }}</time>
      </header>

      <h3 class="srow__title">
        <a :href="post.url" target="_blank" rel="noopener">{{ localized(post.title) }}</a>
      </h3>

      <p v-if="post.summary" class="muted srow__summary">{{ localized(post.summary) }}</p>

      <div v-if="expanded && embed" class="srow__embed" :class="`srow__embed--${embed.aspect}`">
        <div
          v-if="isFbPost && fbState !== 'failed'"
          ref="fbBox"
          class="srow__fb"
          :class="{ 'is-loading': fbState === 'loading' }"
          :style="fbState === 'ready' && fbScale < 1 ? { height: `${Math.ceil(fbHeight * fbScale)}px` } : undefined"
        >
          <div
            ref="fbInner"
            class="srow__fbinner"
            :style="fbScale < 1 ? { width: `${FB_POST_MIN}px`, transform: `scale(${fbScale})` } : undefined"
          >
            <div class="fb-post" :data-href="post.url" :data-width="fbWidth" data-show-text="true" :data-lazy="false" />
          </div>
        </div>
        <div v-else class="srow__frame" :style="scaledStyle ? { height: `${Math.ceil(fbPostHeight * fbScale)}px`, overflow: 'hidden' } : undefined">
        <iframe
          ref="frame"
          :src="embed.embedUrl"
          :style="scaledStyle ?? (igHeight ? { height: `${igHeight}px` } : undefined)"
          scrolling="yes"
          :title="localized(post.title)"
          loading="lazy"
          referrerpolicy="strict-origin-when-cross-origin"
          allow="autoplay; clipboard-write; encrypted-media; picture-in-picture; fullscreen"
          allowfullscreen
        />
        </div>
        <p class="muted srow__privacy">{{ t('updates.embedPrivacyNote', { platform: platformMeta[post.platform].label }) }}</p>
      </div>

      <footer class="srow__actions">
        <button v-if="embed" type="button" class="btn-plain" :aria-expanded="expanded" @click="toggle">
          <Icon :name="expanded ? 'ph:caret-up' : 'ph:play-circle-duotone'" />
          {{ expanded ? t('updates.hideEmbed') : t('updates.watchHere') }}
        </button>
        <a :href="post.url" target="_blank" rel="noopener" class="srow__ext">
          {{ t('updates.openOn', { platform: platformMeta[post.platform].label }) }} <Icon name="ph:arrow-up-right" />
        </a>
      </footer>
    </div>
  </article>
</template>

<style scoped>
.srow {
  display: grid; gap: 0.9rem 1.35rem; padding-block: 1.25rem;
  border-bottom: 1px solid var(--line);
  align-items: start;
}
.srow:last-child { border-bottom: 0; }
.srow--pinned { box-shadow: 3px 0 0 var(--accent) inset; padding-left: 0.9rem; }

.srow__media { position: relative; border-radius: 6px; overflow: hidden; border: 1px solid var(--line); background: var(--bg-alt); }
.srow__media img { width: 100%; aspect-ratio: 16 / 10; object-fit: cover; object-position: center 20%; display: block; }
.srow__play {
  position: absolute; inset: auto auto 0.5rem 0.5rem; width: 2rem; height: 2rem; border-radius: 50%;
  display: grid; place-items: center; background: rgb(0 0 0 / 0.72); color: #fff; font-size: 0.9rem;
}

.srow__body { display: grid; gap: 0.4rem; min-width: 0; }
.srow__meta { display: flex; flex-wrap: wrap; align-items: center; gap: 0.35rem 0.75rem; font-size: 0.8rem; }
.srow__plat { display: inline-flex; align-items: center; gap: 0.3rem; font-weight: 600; color: var(--text); }
.srow__cat { padding: 0.08rem 0.5rem; border-radius: 999px; background: var(--bg-alt); color: var(--muted); border: 1px solid var(--line); }
.srow__event { display: inline-flex; align-items: center; gap: 0.25rem; padding: 0.08rem 0.5rem; border-radius: 999px; background: color-mix(in srgb, var(--accent) 14%, transparent); color: var(--accent); font-weight: 600; }
.srow__pin { display: inline-flex; align-items: center; gap: 0.25rem; color: var(--accent); font-weight: 500; }
.srow__date { margin-left: auto; font-variant-numeric: tabular-nums; }

.srow__title { font-size: 1.12rem; line-height: 1.35; }
.srow__title a { text-decoration-color: transparent; }
.srow__title a:hover { text-decoration-color: var(--accent); }
.srow__summary { font-size: 0.95rem; max-width: 66ch; }

.srow__embed { margin-top: 0.35rem; display: grid; gap: 0.35rem; }
/* Embeds follow the screen: videos keep their shape, posts get a tall frame that scrolls inside. */
.srow__embed iframe { display: block; width: 100%; border: 1px solid var(--line); border-radius: 6px; background: var(--bg-alt); }
.srow__embed--video iframe { max-width: 40rem; aspect-ratio: 16 / 9; height: auto; }
.srow__embed--vertical iframe { max-width: min(21rem, 100%); aspect-ratio: 9 / 16; height: auto; max-height: 80vh; }
.srow__embed--post iframe { max-width: 35rem; height: min(78vh, 46rem); }
.srow__privacy { font-size: 0.78rem; }

/* Facebook post drawn by Facebook's script: as tall as the post itself. */
.srow__fb { max-width: 35rem; overflow: hidden; border-radius: 6px; }
.srow__fb.is-loading { min-height: 16rem; background: var(--bg-alt); border: 1px solid var(--line); }
.srow__fbinner { transform-origin: top left; }
.srow__fbinner :deep(.fb-post), .srow__fbinner :deep(.fb-post > span), .srow__fbinner :deep(iframe) { display: block; max-width: 100%; }

.srow__actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem 1.25rem; margin-top: 0.25rem; }
.srow__actions .btn-plain { display: inline-flex; align-items: center; gap: 0.35rem; }
.srow__ext { display: inline-flex; align-items: center; gap: 0.25rem; font-size: 0.88rem; }

@media (min-width: 720px) {
  .srow:has(> .srow__media) { grid-template-columns: 13.5rem minmax(0, 1fr); }
}
</style>
