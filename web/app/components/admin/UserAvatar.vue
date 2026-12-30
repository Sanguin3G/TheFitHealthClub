<script setup lang="ts">
// A person's avatar in the admin: the gym's logo, or one of a small set of medallions by role and job.
// The keys are checked by the API (Avatars.Keys); the names people see are in avatarChoices below.
import { avatarChoices } from '~/utils/avatars'

const props = defineProps<{ avatar?: string | null }>()
const { data: site } = useSite()
const choice = computed(() => avatarChoices.find(a => a.key === props.avatar))
// Icon names stay in a .vue file: the icon bundler doesn't look inside .ts files.
const icons: Record<string, string> = {
  owner: 'ph:crown-simple-duotone', manager: 'ph:clipboard-text-duotone', reception: 'ph:headset-duotone',
  gym: 'ph:barbell-duotone', pilates: 'ph:person-simple-tai-chi-duotone', mat: 'ph:flower-lotus-duotone',
  boxing: 'ph:boxing-glove-duotone', cardio: 'ph:heartbeat-duotone',
  content: 'ph:camera-duotone', marketing: 'ph:megaphone-duotone', dev: 'ph:code-duotone',
}
</script>

<template>
  <span class="avatar" :class="{ 'avatar--logo': !choice }" :style="choice ? { '--a': choice.from, '--b': choice.to, '--ink': choice.ink } : undefined" aria-hidden="true">
    <Icon v-if="choice" :name="icons[choice.key]!" />
    <img v-else-if="site?.logoUrl" :src="site.logoUrl" alt="">
    <Icon v-else name="ph:user-duotone" />
  </span>
</template>

<style scoped>
/* A dark medallion in both themes, lit from above like the gym's ceiling, with a gold rim like the logo's. */
.avatar {
  position: relative; flex-shrink: 0; display: grid; place-items: center; overflow: hidden;
  width: var(--avatar, 2.25rem); aspect-ratio: 1; border-radius: 50%; font-size: calc(var(--avatar, 2.25rem) * 0.56);
  color: var(--ink, #ecd9b0); background: radial-gradient(120% 90% at 50% 0, var(--a, #2f4a3d), var(--b, #14201a) 75%);
  box-shadow: 0 0 0 1px #d0ab70, 0 0 0.6rem -0.15rem var(--glow, transparent);
}
/* The ceiling light, and a floor for the figure to stand on. */
.avatar:not(.avatar--logo)::before { content: ''; position: absolute; inset: 9% 22% auto; height: 3%; border-radius: 99px; background: #ffe2a8; box-shadow: 0 0 calc(var(--avatar, 2.25rem) * 0.16) calc(var(--avatar, 2.25rem) * 0.03) rgb(255 214 140 / 0.55); }
.avatar:not(.avatar--logo)::after { content: ''; position: absolute; inset: 82% 0 0; background: rgb(0 0 0 / 0.28); border-top: 1px solid rgb(255 226 168 / 0.22); }
.avatar > .iconify { position: relative; z-index: 1; margin-top: 8%; }
.avatar--logo > .iconify { margin-top: 0; }
.avatar img { width: 100%; height: 100%; object-fit: cover; }
</style>
