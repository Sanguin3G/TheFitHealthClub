<script setup lang="ts">
import type { Service } from '~/types/site'

// Home page summary: one line per service with its starting price. The full price list is the pricing page.
const props = defineProps<{ services: Service[] }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const fromPrice = (s: Service) => {
  const priced = s.plans.filter(p => p.priceVnd != null)
  if (!priced.length) return t('prices.contact')

  const monthly = priced.map(p => p.perMonthVnd).filter((v): v is number => v != null)
  const dayPass = priced.find(p => p.validityDays === 1 && p.sessions === 1)
  if (dayPass && !monthly.length) return t('pricing.perDay', { price: fmt.price(dayPass.priceVnd) })

  if (monthly.length) return t('pricing.fromPerMonth', { price: fmt.price(Math.min(...monthly)) })

  const perSession = priced.map(p => p.perSessionVnd).filter((v): v is number => v != null)
  if (perSession.length) return t('pricing.fromPerSession', { price: fmt.price(Math.min(...perSession)) })

  return t('pricing.from', { price: fmt.price(Math.min(...priced.map(p => p.priceVnd!))) })
}
const summaryLabel = (s: Service) => (s.format ? localized(s.format) : t('pricing.plans', { n: s.plans.length }))
const visible = computed(() => props.services.filter(s => s.plans.length))
</script>

<template>
  <div class="columns">
    <div v-for="s in visible" :key="s.id" class="board">
      <h3 class="group__title"><Icon :name="s.icon" /> {{ localized(s.name) }}</h3>
      <div class="leader">
        <span>{{ summaryLabel(s) }}</span>
        <span class="leader__fill" aria-hidden="true" />
        <span>{{ fromPrice(s) }}</span>
      </div>
    </div>
  </div>
</template>
