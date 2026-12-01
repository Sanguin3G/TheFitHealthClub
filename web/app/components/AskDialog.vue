<script setup lang="ts">
import type { FormFailure } from '~/composables/usePublicForm'

// "Hỏi tư vấn": name + phone + what they're interested in.
const { t, locale } = useI18n()
const localized = useLocalized()
const { data: site } = useSite()
const links = useContactLinks(site)
const ask = useAsk()

const widget = ref<HTMLElement>()
const turnstile = useTurnstile(widget)
const form = reactive({ name: '', phone: '', preferredContact: 'zalo', topic: '', message: '', website: '' })
const busy = ref(false)
const sent = ref(false)
const failure = ref<FormFailure | null>(null)

const topics = computed(() => (site.value?.services ?? []).flatMap((s) => {
  const name = localized(s.name)
  return [name, ...s.plans.map(p => `${name} · ${localized(p.name)}`)]
}))

function onOpened() {
  sent.value = false
  failure.value = null
  form.topic = ask.state.value.topic
  turnstile.mount()
}
watch(() => ask.state.value.open, (open) => { if (!open) turnstile.unmount() })

async function submit() {
  busy.value = true
  failure.value = await sendPublicForm('contact', {
    name: form.name, phone: form.phone, preferredContact: form.preferredContact, topic: form.topic || null,
    message: form.message || null, website: form.website, language: locale.value, token: turnstile.token.value,
  })
  busy.value = false
  if (!failure.value) { sent.value = true; form.message = '' }
  else turnstile.reset()
}
const fieldError = (f: string) => failure.value?.kind === 'fields' && failure.value.fields.includes(f)
</script>

<template>
  <SiteDialog :open="ask.state.value.open" :title="t('ask.title')" @close="ask.close()" @opened="onOpened">
    <div v-if="sent" class="sd-done">
      <Icon name="ph:check-circle-duotone" />
      <p>{{ t('ask.sent') }}</p>
      <button type="button" class="btn" @click="ask.close()">{{ t('ask.close') }}</button>
    </div>

    <form v-else class="sd-form" novalidate @submit.prevent="submit">
      <p class="muted">{{ t('ask.lead') }}</p>
      <label class="field" :class="{ 'field--bad': fieldError('name') }">
        <span>{{ t('ask.name') }}</span>
        <input v-model="form.name" name="name" autocomplete="name" maxlength="100" required>
        <small v-if="fieldError('name')">{{ t('form.errors.name') }}</small>
      </label>
      <label class="field" :class="{ 'field--bad': fieldError('phone') }">
        <span>{{ t('ask.phone') }}</span>
        <input v-model="form.phone" name="phone" type="tel" inputmode="tel" autocomplete="tel" maxlength="20" required>
        <small v-if="fieldError('phone')">{{ t('form.errors.phone') }}</small>
      </label>
      <fieldset class="field field--inline">
        <legend>{{ t('ask.via') }}</legend>
        <label><input v-model="form.preferredContact" type="radio" value="zalo"> {{ t('ask.viaZalo') }}</label>
        <label><input v-model="form.preferredContact" type="radio" value="phone"> {{ t('ask.viaPhone') }}</label>
      </fieldset>
      <label class="field">
        <span>{{ t('ask.topic') }}</span>
        <select v-model="form.topic" name="topic">
          <option value="">{{ t('ask.topicAny') }}</option>
          <option v-for="o in topics" :key="o" :value="o">{{ o }}</option>
        </select>
      </label>
      <label class="field" :class="{ 'field--bad': fieldError('message') }">
        <span>{{ t('ask.message') }}</span>
        <textarea v-model="form.message" name="message" rows="3" maxlength="1000" />
        <small v-if="fieldError('message')">{{ t('form.errors.message') }}</small>
      </label>
      <!-- Hidden from people; bots fill it in. -->
      <label class="sr-only" aria-hidden="true">Website <input v-model="form.website" tabindex="-1" autocomplete="off"></label>

      <div ref="widget" class="sd-form__check" />
      <FormProblem :failure="failure" :verify-failed="turnstile.failed.value" :zalo="links?.zalo" />

      <div class="sd-form__actions">
        <button type="submit" class="btn" :disabled="busy">
          <Icon :name="busy ? 'ph:spinner-gap' : 'ph:paper-plane-tilt-duotone'" :class="{ spin: busy }" />
          {{ busy ? t('ask.sending') : t('ask.send') }}
        </button>
        <a v-if="links" :href="links.zalo" target="_blank" rel="noopener"><Icon name="simple-icons:zalo" size="1.4em" /> {{ t('pricing.askZalo') }}</a>
      </div>
      <p class="muted sd-form__note">{{ t('ask.privacy') }}</p>
    </form>
  </SiteDialog>
</template>
