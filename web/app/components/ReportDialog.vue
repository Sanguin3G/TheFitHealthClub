<script setup lang="ts">
import type { FormFailure } from '~/composables/usePublicForm'

// "Báo lỗi": a visitor tells the developer something on the site doesn't work. The page and any error code are added automatically.
const { t } = useI18n()
const localePath = useLocalePath()
const { data: site } = useSite()
const links = useContactLinks(site)
const report = useReport()

const widget = ref<HTMLElement>()
const turnstile = useTurnstile(widget)
const form = reactive({ description: '', contact: '', website: '' })
const photos = ref<File[]>([])
const busy = ref(false)
const sent = ref(false)
const failure = ref<FormFailure | null>(null)

function onOpened() { sent.value = false; failure.value = null; turnstile.mount() }
watch(() => report.state.value.open, (open) => { if (!open) turnstile.unmount() })

async function submit() {
  busy.value = true
  failure.value = await sendPublicForm('report', {
    description: form.description, contact: form.contact || null, pageUrl: window.location.href,
    errorCode: report.state.value.errorCode || null, website: form.website, token: turnstile.token.value,
  }, photos.value)
  busy.value = false
  if (!failure.value) { sent.value = true; form.description = ''; photos.value = [] }
  else turnstile.reset()
}
const bad = computed(() => failure.value?.kind === 'fields' && failure.value.fields.includes('description'))
</script>

<template>
  <SiteDialog :open="report.state.value.open" :title="t('report.title')" @close="report.close()" @opened="onOpened">
    <div v-if="sent" class="sd-done">
      <Icon name="ph:check-circle-duotone" />
      <p>{{ t('report.sent') }}</p>
      <button type="button" class="btn" @click="report.close()">{{ t('ask.close') }}</button>
    </div>

    <form v-else class="sd-form" novalidate @submit.prevent="submit">
      <p class="muted">{{ t('report.lead') }}</p>
      <p v-if="report.state.value.errorCode" class="muted">{{ t('form.problems.code', { code: report.state.value.errorCode }) }}</p>
      <label class="field" :class="{ 'field--bad': bad }">
        <span>{{ t('report.what') }}</span>
        <textarea v-model="form.description" rows="4" maxlength="2000" :placeholder="t('report.placeholder')" />
        <small v-if="bad">{{ t('form.errors.description') }}</small>
      </label>
      <PhotoAttach
        v-model="photos" :label="t('photos.screenshots')" :hint="t('photos.reportHint')"
        :bad="failure?.kind === 'fields' && failure.fields.includes('photos')"
        :error="failure?.kind === 'fields' ? failure.messages.photos : undefined"
      />
      <label class="field">
        <span>{{ t('report.contact') }}</span>
        <input v-model="form.contact" maxlength="120" autocomplete="tel">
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
      <p class="muted sd-form__note">
        {{ t('report.privacy') }}
        <NuxtLink :to="localePath({ name: 'privacy' })" @click="report.close()">{{ t('privacy.link') }}</NuxtLink>
      </p>
    </form>
  </SiteDialog>
</template>
