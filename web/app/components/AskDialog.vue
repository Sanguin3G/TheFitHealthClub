<script setup lang="ts">
import type { FormFailure } from '~/composables/usePublicForm'

// "Hỏi tư vấn": name + phone + what they're interested in. Native <dialog>: Esc, backdrop click and X all close it.
const { t, locale } = useI18n()
const localized = useLocalized()
const { data: site } = useSite()
const links = useContactLinks(site)
const ask = useAsk()

const dialog = ref<HTMLDialogElement>()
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

watch(() => ask.state.value.open, async (open) => {
  if (open) {
    sent.value = false
    failure.value = null
    form.topic = ask.state.value.topic
    dialog.value?.showModal()
    await nextTick()
    turnstile.mount()
  }
  else {
    dialog.value?.close()
    turnstile.unmount()
  }
})

const onBackdrop = (e: MouseEvent) => { if (e.target === dialog.value) ask.close() }

async function submit() {
  busy.value = true
  failure.value = null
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
  <dialog ref="dialog" class="ask" :aria-label="t('ask.title')" @close="ask.close()" @click="onBackdrop">
    <div class="ask__body">
      <header class="ask__head">
        <h2>{{ t('ask.title') }}</h2>
        <button type="button" class="ask__x" :aria-label="t('ask.close')" @click="ask.close()"><Icon name="ph:x" /></button>
      </header>

      <div v-if="sent" class="ask__done">
        <Icon name="ph:check-circle-duotone" class="ask__done-icon" />
        <p>{{ t('ask.sent') }}</p>
        <button type="button" class="btn" @click="ask.close()">{{ t('ask.close') }}</button>
      </div>

      <form v-else class="ask__form" novalidate @submit.prevent="submit">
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
        <label class="field">
          <span>{{ t('ask.message') }}</span>
          <textarea v-model="form.message" name="message" rows="3" maxlength="1000" />
        </label>

        <!-- Hidden from people; bots fill it in. -->
        <label class="sr-only" aria-hidden="true">Website <input v-model="form.website" tabindex="-1" autocomplete="off"></label>

        <div ref="widget" class="ask__check" />
        <FormProblem :failure="failure" :verify-failed="turnstile.failed.value" :zalo="links?.zalo" />

        <div class="ask__actions">
          <button type="submit" class="btn" :disabled="busy">
            <Icon :name="busy ? 'ph:spinner-gap' : 'ph:paper-plane-tilt-duotone'" :class="{ spin: busy }" />
            {{ busy ? t('ask.sending') : t('ask.send') }}
          </button>
          <a v-if="links" :href="links.zalo" target="_blank" rel="noopener" class="ask__alt"><Icon name="simple-icons:zalo" size="1.4em" /> {{ t('pricing.askZalo') }}</a>
        </div>
        <p class="muted ask__privacy">{{ t('ask.privacy') }}</p>
      </form>
    </div>
  </dialog>
</template>

<style scoped>
.ask {
  width: min(30rem, calc(100vw - 2rem)); max-height: calc(100dvh - 2rem); padding: 0; color: var(--text);
  background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent); border-radius: 2px 2px 10px 10px;
  box-shadow: 0 24px 60px -20px rgb(0 0 0 / 0.5);
}
.ask[open] { animation: ask-in 0.22s cubic-bezier(0.2, 0.8, 0.2, 1); }
.ask::backdrop { background: rgb(10 12 11 / 0.55); backdrop-filter: blur(2px); }
@keyframes ask-in { from { opacity: 0; transform: translateY(12px) scale(0.98); } }
.ask__body { padding: 1.25rem 1.25rem 1rem; }
.ask__head { display: flex; align-items: center; justify-content: space-between; margin-bottom: 0.5rem; }
.ask__head h2 { font-size: 1.3rem; }
.ask__x { font: inherit; font-size: 1.2rem; background: none; border: 0; color: var(--muted); cursor: pointer; padding: 0.3rem; border-radius: 4px; }
.ask__x:hover { color: var(--text); background: var(--bg-alt); }
.ask__form { display: grid; gap: 0.85rem; }
.ask__check:empty { display: none; }
.ask__actions { display: flex; align-items: center; gap: 1rem; flex-wrap: wrap; }
.ask__alt { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.9rem; }
.ask__privacy { font-size: 0.8rem; }
.ask__done { display: grid; justify-items: center; gap: 0.75rem; text-align: center; padding: 1rem 0 0.5rem; }
.ask__done-icon { font-size: 2.6rem; color: var(--accent); }
.spin { animation: spin 1s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
</style>
