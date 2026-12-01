<script setup lang="ts">
import type { NuxtError } from '#app'

// Whole-page errors, explained for visitors: what happened, whether it's their fault, what to do next.
// A reference code and a collapsed technical section are there for whoever fixes it.
const props = defineProps<{ error: NuxtError<{ code?: string, cause?: string }> }>()
const { t } = useI18n()
const localePath = useLocalePath()
const report = useReport()
const route = useRoute()

const status = computed(() => props.error.statusCode ?? 500)
const kind = computed(() => (status.value === 404 ? 'notFound' : status.value === 503 || status.value === 502 ? 'unavailable' : 'broken'))
const code = props.error.data?.code ?? Math.random().toString(16).slice(2, 10)
const when = new Date().toLocaleString('vi-VN', { timeZone: 'Asia/Ho_Chi_Minh' })
if (import.meta.client && status.value !== 404) console.error(`[The Fit] error ${code}`, props.error)

useSeoMeta({ title: () => t(`errorPage.${kind.value}.title`), robots: 'noindex' })

const retry = () => clearError({ redirect: route.fullPath })
</script>

<template>
  <NuxtLayout v-if="kind === 'notFound'">
    <ErrorBody :kind="kind" :status="status" :code="code" :when="when" :error="error" @retry="retry" @report="report.open(code)" />
  </NuxtLayout>
  <!-- When content can't load, the normal layout can't either: a bare page that needs nothing from the API. -->
  <div v-else class="bare">
    <p class="bare__brand"><NuxtLink :to="localePath('/')">The Fit Gym & Pilates</NuxtLink></p>
    <ErrorBody :kind="kind" :status="status" :code="code" :when="when" :error="error" @retry="retry" @report="report.open(code)" />
    <ReportDialog />
  </div>
</template>

<style scoped>
.bare { min-height: 100dvh; background: var(--bg); padding-top: 2rem; }
.bare__brand { max-width: var(--max); margin: 0 auto; padding-inline: var(--gutter); font-weight: 600; }
.bare__brand a { text-decoration: none; }
</style>
