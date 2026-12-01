<script setup lang="ts">
import type { FormFailure } from '~/composables/usePublicForm'

// "Viết đánh giá": members review the studio here, optionally with photos. It appears after the owner approves it.
// Email / phone are optional and only for the studio to check it's a real member: never shown on the site.
const open = defineModel<boolean>({ required: true })
const { t, locale } = useI18n()
const localePath = useLocalePath()
const { data: site } = useSite()
const links = useContactLinks(site)

const widget = ref<HTMLElement>()
const turnstile = useTurnstile(widget)
const blank = () => ({ authorName: '', rating: 0, text: '', email: '', phone: '', shortName: false, website: '' })
const form = reactive(blank())
const photos = ref<File[]>([])
const busy = ref(false)
const sent = ref(false)
const failure = ref<FormFailure | null>(null)

function onOpened() { sent.value = false; failure.value = null; turnstile.mount() }
watch(open, (v) => { if (!v) turnstile.unmount() })

async function submit() {
  busy.value = true
  failure.value = await sendPublicForm('review', { ...form, language: locale.value, token: turnstile.token.value }, photos.value)
  busy.value = false
  if (!failure.value) { sent.value = true; Object.assign(form, blank()); photos.value = [] }
  else turnstile.reset()
}
const bad = (f: string) => failure.value?.kind === 'fields' && failure.value.fields.includes(f)
const shortPreview = computed(() => {
  const parts = form.authorName.trim().split(/\s+/)
  return parts.length < 2 ? form.authorName.trim() : `${parts.at(-1)} ${parts[0]![0]!.toUpperCase()}.`
})
</script>

<template>
  <SiteDialog :open="open" :title="t('reviews.write')" @close="open = false" @opened="onOpened">
    <div v-if="sent" class="sd-done">
      <Icon name="ph:check-circle-duotone" />
      <p>{{ t('reviews.thanks') }}</p>
      <button type="button" class="btn" @click="open = false">{{ t('ask.close') }}</button>
    </div>

    <form v-else class="sd-form" novalidate @submit.prevent="submit">
      <p class="muted">{{ t('reviews.writeLead') }}</p>

      <fieldset class="field" :class="{ 'field--bad': bad('rating') }">
        <legend>{{ t('reviews.yourRating') }}</legend>
        <div class="stars" role="radiogroup" :aria-label="t('reviews.yourRating')">
          <label v-for="n in 5" :key="n" class="star" :class="{ on: n <= form.rating }">
            <input v-model="form.rating" type="radio" name="rating" :value="n" class="star__input">
            <Icon name="ph:star-fill" aria-hidden="true" />
            <span class="sr-only">{{ t('reviews.stars', { n }) }}</span>
          </label>
        </div>
        <small v-if="bad('rating')">{{ t('reviews.pickStars') }}</small>
      </fieldset>

      <label class="field" :class="{ 'field--bad': bad('text') }">
        <span>{{ t('reviews.yourReview') }}</span>
        <textarea v-model="form.text" rows="4" maxlength="2000" />
        <small v-if="bad('text')">{{ t('reviews.textLength') }}</small>
      </label>

      <PhotoAttach
        v-model="photos" :label="t('photos.label')" :hint="t('photos.reviewHint')"
        :bad="bad('photos')" :error="failure?.kind === 'fields' ? failure.messages.photos : undefined"
      />

      <label class="field" :class="{ 'field--bad': bad('authorName') }">
        <span>{{ t('ask.name') }}</span>
        <input v-model="form.authorName" maxlength="80" autocomplete="name">
        <small v-if="bad('authorName')">{{ t('form.errors.name') }}</small>
      </label>
      <label class="check">
        <input v-model="form.shortName" type="checkbox">
        <span>{{ t('reviews.shortName') }}<template v-if="form.shortName && form.authorName.trim()"> ({{ shortPreview }})</template></span>
      </label>

      <fieldset class="private">
        <legend><Icon name="ph:lock-simple-duotone" /> {{ t('reviews.privateTitle') }}</legend>
        <p class="muted">{{ t('reviews.privateLead') }}</p>
        <label class="field" :class="{ 'field--bad': bad('email') }">
          <span>Email</span>
          <input v-model="form.email" type="email" inputmode="email" autocomplete="email" maxlength="254">
          <small v-if="bad('email')">{{ t('form.errors.email') }}</small>
        </label>
        <label class="field" :class="{ 'field--bad': bad('phone') }">
          <span>{{ t('ask.phone') }}</span>
          <input v-model="form.phone" type="tel" inputmode="tel" autocomplete="tel" maxlength="20">
          <small v-if="bad('phone')">{{ t('form.errors.phone') }}</small>
        </label>
      </fieldset>

      <label class="sr-only" aria-hidden="true">Website <input v-model="form.website" tabindex="-1" autocomplete="off"></label>
      <div ref="widget" class="sd-form__check" />
      <FormProblem :failure="failure" :verify-failed="turnstile.failed.value" :zalo="links?.zalo" />

      <div class="sd-form__actions">
        <button type="submit" class="btn" :disabled="busy">
          <Icon :name="busy ? 'ph:spinner-gap' : 'ph:paper-plane-tilt-duotone'" :class="{ spin: busy }" />
          {{ busy ? t('ask.sending') : t('ask.send') }}
        </button>
      </div>
      <p class="muted sd-form__note">
        {{ t('reviews.moderated') }}
        <NuxtLink :to="localePath({ name: 'privacy' })" @click="open = false">{{ t('privacy.link') }}</NuxtLink>
      </p>
    </form>
  </SiteDialog>
</template>

<style scoped>
.stars { display: flex; gap: 0.15rem; font-size: 1.9rem; }
.star { position: relative; cursor: pointer; color: var(--line); line-height: 1; padding: 0.1rem; border-radius: 4px; transition: color 0.12s ease, transform 0.12s ease; }
/* The real radio stays for keyboard and screen readers, but is invisible (beats the shared .field radio style). */
.field .star .star__input { position: absolute; inset: 0; width: 100%; height: 100%; margin: 0; opacity: 0; cursor: pointer; }
.star.on { color: var(--accent); }
.stars:hover .star { color: var(--accent); }
.stars .star:hover ~ .star { color: var(--line); }
.star:hover { transform: scale(1.1); }
.star:has(.star__input:focus-visible) { outline: 2px solid var(--accent); outline-offset: 1px; }

.check { display: flex; align-items: center; gap: 0.5rem; font-size: 0.9rem; cursor: pointer; margin-top: -0.4rem; }
.check input { accent-color: var(--brand-hi); width: 1rem; height: 1rem; }
.private { display: grid; gap: 0.75rem; margin: 0; padding: 0.75rem 0.9rem 0.9rem; border: 1px dashed var(--line); border-radius: 8px; }
.private legend { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.9rem; font-weight: 500; padding: 0 0.3rem; }
.private .muted { font-size: 0.82rem; margin-top: -0.25rem; }
</style>
