<script setup lang="ts">
const { t, locale, locales } = useI18n()
const switchLocalePath = useSwitchLocalePath()

const flags: Record<string, string> = { vi: 'flag:vn-4x3', en: 'flag:gb-4x3', zh: 'flag:cn-4x3' }
</script>

<template>
  <PopMenu :label="t('lang.label')">
    <template #trigger>
      <Icon :name="flags[locale]!" class="flag" />
      <span>{{ locale.toUpperCase() }}</span>
    </template>
    <NuxtLink
      v-for="l in locales"
      :key="l.code"
      :to="switchLocalePath(l.code)"
      :lang="l.language"
      class="pop-item"
      role="menuitemradio"
      :aria-checked="l.code === locale"
    >
      <Icon :name="flags[l.code]!" class="flag" />
      <span>{{ l.name }}</span>
      <Icon v-if="l.code === locale" name="ph:check" class="pop-item__check" />
      <span v-else class="pop-item__end">{{ l.code.toUpperCase() }}</span>
    </NuxtLink>
  </PopMenu>
</template>
