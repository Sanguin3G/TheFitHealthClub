<script setup lang="ts">
import type { Price, PriceCategory } from '~/types/site'

// Menu-style price boards, one per service. `limit` shows only the first rows (home preview).
const props = defineProps<{ prices: Price[], limit?: number }>()
const { t } = useI18n()
const localized = useLocalized()
const fmt = useFormat()

const order: PriceCategory[] = ['Gym', 'PersonalTraining', 'Pilates', 'Stretching']
const groups = computed(() =>
  order
    .map(c => ({ category: c, items: props.prices.filter(p => p.category === c).slice(0, props.limit ?? 99) }))
    .filter(g => g.items.length))
</script>

<template>
  <div class="columns">
    <div v-for="group in groups" :key="group.category" class="board">
      <h3 class="group__title">{{ t(`prices.${group.category}`) }}</h3>
      <div v-for="item in group.items" :key="item.id" class="leader">
        <span>{{ localized(item.name) }}</span>
        <span class="leader__fill" aria-hidden="true" />
        <span>{{ fmt.price(item.priceVnd) }}</span>
      </div>
    </div>
  </div>
</template>
