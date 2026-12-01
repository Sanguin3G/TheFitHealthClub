<script setup lang="ts">
import type { Service } from '~/types/site'

// Home page summary: one line per service with its starting price. The full price list is the pricing page.
const props = defineProps<{ services: Service[] }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const fromPrice = (s: Service) => {
  const prices = s.plans.map(p => p.priceVnd).filter((v): v is number => v != null)
  return prices.length ? t('pricing.from', { price: fmt.price(Math.min(...prices)) }) : t('prices.contact')
}
const visible = computed(() => props.services.filter(s => s.plans.length))
</script>

<template>
  <div class="columns">
    <div v-for="s in visible" :key="s.id" class="board">
      <h3 class="group__title"><Icon :name="s.icon" /> {{ localized(s.name) }}</h3>
      <div class="leader">
        <span>{{ t('pricing.plans', { n: s.plans.length }) }}</span>
        <span class="leader__fill" aria-hidden="true" />
        <span>{{ fromPrice(s) }}</span>
      </div>
    </div>
  </div>
</template>
