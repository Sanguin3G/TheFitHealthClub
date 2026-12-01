<script setup lang="ts">
import type { FormFailure } from '~/composables/usePublicForm'

// "Viết đánh giá": members review the studio here. It appears on the page after the owner approves it.
const open = defineModel<boolean>({ required: true })
const { t, locale } = useI18n()
const { data: site } = useSite()
const links = useContactLinks(site)

const widget = ref<HTMLElement>()
const turnstile = useTurnstile(widget)
const form = reactive({ authorName: '', rating: 0, text: '', website: '' })
const busy = ref(false)
const sent = ref(false)
const failure = ref<FormFailure | null>(null)

function onOpened() { sent.value = false; failure.value = null; turnstile.mount() }
watch(open, (v) => { if (!v) turnstile.unmount() })

async function submit() {
  busy.value = true
  failure.value = await sendPublicForm('review', {
    authorName: form.authorName, rating: form.rating, text: form.text, language: locale.value,
    website: form.website, token: turnstile.token.value,
  })
  busy.value = false
  if (!failure.value) { sent.value = true; Object.assign(form, { authorName: '', rating: 0, text: '' }) }
  else turnstile.reset()
}
const bad = (f: string) => failure.value?.kind === 'fields' && failure.value.fields.includes(f)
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
          <label v-for="n in 5" :key="n" :class="{ on: n <= form.rating }">
            <input v-model="form.rating" type="radio" name="rating" :value="n" class="sr-only">
            <Icon name="ph:star-fill" /><span class="sr-only">{{ n }}</span>
          </label>
        </div>
        <small v-if="bad('rating')">{{ t('reviews.pickStars') }}</small>
      </fieldset>
      <label class="field" :class="{ 'field--bad': bad('text') }">
        <span>{{ t('reviews.yourReview') }}</span>
        <textarea v-model="form.text" rows="4" maxlength="2000" />
        <small v-if="bad('text')">{{ t('reviews.textLength') }}</small>
      </label>
      <label class="field" :class="{ 'field--bad': bad('authorName') }">
        <span>{{ t('ask.name') }}</span>
        <input v-model="form.authorName" maxlength="80" autocomplete="name">
        <small v-if="bad('authorName')">{{ t('form.errors.name') }}</small>
      </label>
      <label class="sr-only" aria-hidden="true">Website <input v-model="form.website" tabindex="-1" autocomplete="off"></label>

      <div ref="widget" class="sd-form__check" />
      <FormProblem :failure="failure" :verify-failed="turnstile.failed.value" :zalo="links?.zalo" />

      <div class="sd-form__actions">
        <button type="submit" class="btn" :disabled="busy">
          <Icon :name="busy ? 'ph:spinner-gap' : 'ph:paper-plane-tilt-duotone'" :class="{ spin: busy }" />
          {{ busy ? t('ask.sending') : t('ask.send') }}
        </button>
      </div>
      <p class="muted sd-form__note">{{ t('reviews.moderated') }}</p>
    </form>
  </SiteDialog>
</template>

<style scoped>
.stars { display: flex; gap: 0.25rem; font-size: 1.9rem; }
.stars label { cursor: pointer; color: var(--line); transition: color 0.12s ease, transform 0.12s ease; }
.stars label.on { color: var(--accent); }
.stars label:hover { transform: scale(1.1); }
.stars:has(label:hover) label { color: var(--accent); }
.stars label:hover ~ label { color: var(--line); }
.stars label:focus-within { outline: 2px solid var(--accent); border-radius: 4px; }
</style>
