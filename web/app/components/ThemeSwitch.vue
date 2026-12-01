<script setup lang="ts">
// Icon-only trigger showing the current mode; menu with all three choices.
const { t } = useI18n()
const colorMode = useColorMode()

const modes = [
  { value: 'system', icon: 'ph:monitor-duotone' },
  { value: 'light', icon: 'ph:sun-duotone' },
  { value: 'dark', icon: 'ph:moon-duotone' },
] as const

const current = computed(() => modes.find(m => m.value === colorMode.preference) ?? modes[0])
</script>

<template>
  <ClientOnly>
    <PopMenu :label="`${t('theme.label')}: ${t(`theme.${current.value}`)}`">
      <template #trigger>
        <Icon :name="current.icon" class="theme__icon" />
      </template>
      <button
        v-for="m in modes"
        :key="m.value"
        type="button"
        class="pop-item"
        role="menuitemradio"
        :aria-checked="m.value === colorMode.preference"
        @click="colorMode.preference = m.value"
      >
        <Icon :name="m.icon" />
        <span>{{ t(`theme.${m.value}`) }}</span>
        <Icon v-if="m.value === colorMode.preference" name="ph:check" class="pop-item__check" />
      </button>
    </PopMenu>
    <template #fallback>
      <span class="theme__placeholder" aria-hidden="true" />
    </template>
  </ClientOnly>
</template>

<style scoped>
.theme__icon { font-size: 1.15rem; }
.theme__placeholder { display: inline-block; width: 2.6rem; height: 2rem; }
</style>
