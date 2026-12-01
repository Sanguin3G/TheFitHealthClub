<script setup lang="ts">
import type { NuxtError } from '#app'

defineProps<{ kind: 'notFound' | 'unavailable' | 'broken', status: number, code: string, when: string, error: NuxtError<{ code?: string, cause?: string }> }>()
const emit = defineEmits<{ retry: [], report: [] }>()
const { t } = useI18n()
const localePath = useLocalePath()
const route = useRoute()
const icons = { notFound: 'ph:signpost-duotone', unavailable: 'ph:plugs-duotone', broken: 'ph:wrench-duotone' }
</script>

<template>
  <section class="err wrap">
    <Icon :name="icons[kind]" class="err__icon" />
    <h1 class="err__title">{{ t(`errorPage.${kind}.title`) }}</h1>
    <p class="err__lead">{{ t(`errorPage.${kind}.lead`) }}</p>
    <p class="muted">{{ t(`errorPage.${kind}.next`) }}</p>

    <div class="err__actions">
      <button v-if="kind !== 'notFound'" type="button" class="btn" @click="emit('retry')"><Icon name="ph:arrow-clockwise" /> {{ t('errorPage.retry') }}</button>
      <NuxtLink :to="localePath('/')" :class="kind === 'notFound' ? 'btn' : 'btn-plain err__plain'"><Icon name="ph:house-duotone" /> {{ t('errorPage.home') }}</NuxtLink>
      <button type="button" class="btn-plain err__plain" @click="emit('report')"><Icon name="ph:bug-beetle-duotone" /> {{ t('report.link') }}</button>
    </div>

    <p v-if="kind !== 'notFound'" class="muted err__code">{{ t('form.problems.code', { code }) }}</p>

    <details class="err__tech">
      <summary>{{ t('errorPage.technical') }}</summary>
      <dl>
        <dt>Status</dt><dd>{{ status }} {{ error.statusMessage }}</dd>
        <dt>Code</dt><dd>{{ code }}</dd>
        <dt>URL</dt><dd>{{ route.fullPath }}</dd>
        <dt>Time</dt><dd>{{ when }} (ICT)</dd>
        <dt>Message</dt><dd>{{ error.data?.cause ?? error.message }}</dd>
      </dl>
    </details>
  </section>
</template>

<style scoped>
.err { padding-block: clamp(3rem, 10vw, 6rem); max-width: 40rem; display: grid; gap: 0.6rem; justify-items: start; }
.err__icon { font-size: 3rem; color: var(--accent); }
.err__title { font-size: clamp(1.8rem, 5vw, 2.6rem); }
.err__lead { font-size: 1.1rem; }
.err__actions { display: flex; flex-wrap: wrap; gap: 0.6rem; margin-top: 1rem; }
.err__plain { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.9rem; padding: 0.65rem 0.95rem; text-decoration: none; }
.err__code { font-size: 0.85rem; margin-top: 0.5rem; }
.err__tech { margin-top: 1.5rem; font-size: 0.82rem; color: var(--muted); width: 100%; }
.err__tech summary { cursor: pointer; }
.err__tech dl { display: grid; grid-template-columns: auto 1fr; gap: 0.2rem 1rem; margin: 0.6rem 0 0; padding: 0.75rem; background: var(--bg-alt); border-radius: 6px; font-family: ui-monospace, monospace; }
.err__tech dd { margin: 0; word-break: break-all; }
</style>
