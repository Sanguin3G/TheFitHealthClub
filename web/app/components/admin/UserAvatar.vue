<script setup lang="ts">
// A person's avatar in the admin: the gym's logo, or a round badge that shows at a glance what the account is for.
// Each has its own colour and its own objects, drawn the way the logo is: white marble shapes with dark gaps
// between them, and one gold part. No lettering: they are mostly seen small, in the menu and the account list.
import { avatarChoices } from '~/utils/avatars'

const props = defineProps<{ avatar?: string | null }>()
const { data: site } = useSite()
const choice = computed(() => avatarChoices.find(a => a.key === props.avatar))
const id = useId()
const marble = `url(#${id})`
</script>

<template>
  <span class="avatar" aria-hidden="true">
    <svg v-if="choice" viewBox="0 0 100 100" :style="{ '--light': choice.light, '--dark': choice.dark }">
      <defs>
        <pattern :id="id" width="60" height="60" patternUnits="userSpaceOnUse" patternTransform="rotate(-24)">
          <rect width="60" height="60" fill="#f3f3f1" />
          <path d="M-2 11C13 6 23 20 39 14S57 18 64 13M10 62C17 44 31 47 35 31S50 10 53-2" fill="none" stroke="#b9bcba" opacity="0.45" />
        </pattern>
      </defs>
      <g class="art">
        <g v-if="choice.key === 'owner'"><!-- the logo's kettlebell, wearing a crown -->
          <path :fill="marble" d="M36 53C26 43 26 27 39 25H61C74 27 74 43 64 53L56.5 49C63 42 63 34.5 57 34.5H43C37 34.5 37 42 43.5 49Z"/>
          <path :fill="marble" d="M50 45C67 45 77 55 77 67 77 76 73 83 67 87H33C27 83 23 76 23 67 23 55 33 45 50 45Z"/>
          <path class="s" d="M24.5 74C38 81 62 81 75.5 74 74 79.5 71.5 84 67 87H33C28.5 84 26 79.5 24.5 74Z"/>
          <path class="g" d="M34 26 29.5 9 41.5 15.5 50 5 58.5 15.5 70.5 9 66 26C56 23 44 23 34 26Z"/>
        </g>
        <g v-else-if="choice.key === 'dev'"><!-- a laptop with code -->
          <rect :fill="marble" x="19" y="23" width="62" height="45" rx="5"/>
          <rect class="d" x="25" y="29" width="50" height="33" rx="2"/>
          <path class="lg" d="M39.5 37.5 31.5 45.5 39.5 53.5M60.5 37.5 68.5 45.5 60.5 53.5M53.5 35.5 46.5 55.5"/>
          <path :fill="marble" d="M10 69H90C90 75 87 78.5 82 78.5H18C13 78.5 10 75 10 69Z"/>
          <path class="s" d="M41 69H59C59 72 57.5 73.5 55.5 73.5H44.5C42.5 73.5 41 72 41 69Z"/>
        </g>
        <g v-else-if="choice.key === 'content'"><!-- a camera and a photo -->
          <g transform="rotate(14 66 30)">
            <rect class="s" x="47" y="12" width="36" height="34" rx="3"/>
            <path :fill="marble" d="M50.5 38 59 25 65 32 70 27 79.5 38Z"/>
            <circle class="g" cx="73.5" cy="20" r="3.5"/>
          </g>
          <path :fill="marble" d="M21 39H32L38 29.5H56L62 39H79C83 39 86 42 86 46V75C86 79 83 82 79 82H21C17 82 14 79 14 75V46C14 42 17 39 21 39Z"/>
          <path class="s" d="M14 50H86V58H14Z"/>
          <circle class="g" cx="49" cy="59.5" r="17.5"/>
          <circle class="d" cx="49" cy="59.5" r="10.5"/>
          <circle class="h" cx="45.5" cy="55.5" r="3"/>
          <rect class="g" x="71" y="43" width="8.5" height="5" rx="2"/>
        </g>
        <g v-else-if="choice.key === 'manager'"><!-- a checklist -->
          <rect class="s" x="22" y="20" width="52" height="66" rx="6"/>
          <rect :fill="marble" x="28" y="27" width="40" height="53" rx="2"/>
          <path class="g" d="M38 27V19C38 17 39 16 41 16H42C43 11 53 11 54 16H55C57 16 58 17 58 19V27Z"/>
          <path class="tk" d="M34 40 37 43 42 36.5M34 53 37 56 42 49.5M34 66 37 69 42 62.5"/>
          <path class="l" d="M48 40.5H62M48 53.5H59M48 66.5H55"/>
          <path class="g" d="M81 42 88 48 66 76 58 80 59.5 70.5Z"/>
          <path class="l" d="M76 48.5 83 54.5"/>
        </g>
        <g v-else-if="choice.key === 'gym'"><!-- a dumbbell over a weight plate -->
          <circle class="s" cx="50" cy="50" r="33"/>
          <circle class="o" cx="50" cy="50" r="24"/>
          <g transform="rotate(-35 50 50)">
            <rect :fill="marble" x="28" y="45" width="44" height="10"/>
            <path class="l" d="M42 47.5V52.5M46 47.5V52.5M50 47.5V52.5M54 47.5V52.5M58 47.5V52.5"/>
            <rect :fill="marble" x="22" y="25" width="12" height="50" rx="5"/>
            <rect :fill="marble" x="66" y="25" width="12" height="50" rx="5"/>
            <rect class="g" x="11" y="32" width="11" height="36" rx="5"/>
            <rect class="g" x="78" y="32" width="11" height="36" rx="5"/>
            <rect :fill="marble" x="5" y="45" width="6" height="10" rx="2"/>
            <rect :fill="marble" x="89" y="45" width="6" height="10" rx="2"/>
          </g>
        </g>
        <g v-else-if="choice.key === 'pilates'"><!-- a lotus inside the Pilates ring -->
          <circle class="ro" cx="50" cy="50" r="35"/>
          <circle class="r" cx="50" cy="50" r="35"/>
          <rect :fill="marble" x="9" y="38" width="11" height="24" rx="5"/>
          <rect :fill="marble" x="80" y="38" width="11" height="24" rx="5"/>
          <path class="s" d="M50 69C36 71 26 64 24 50 34 49 45 55 50 69Z"/>
          <path class="s" d="M50 69C64 71 74 64 76 50 66 49 55 55 50 69Z"/>
          <path :fill="marble" d="M50 69C37 64 31 52 34 38 45 42 52 54 50 69Z"/>
          <path :fill="marble" d="M50 69C63 64 69 52 66 38 55 42 48 54 50 69Z"/>
          <path :fill="marble" d="M50 26C60 38 61 55 50 69 39 55 40 38 50 26Z"/>
          <path class="g" d="M50 47C54 53 54 62 50 69 46 62 46 53 50 47Z"/>
        </g>
        <g v-else-if="choice.key === 'boxing'"><!-- a pair of gloves -->
          <g transform="translate(95 9) scale(-.78 .78) rotate(-13 50 50)">
            <path class="s" d="M36 66C31 56 30 44 31 32 32 16 43 9 56 10 71 11 79 22 78 38 77 50 73 58 70 66Z"/>
            <path class="l" d="M46 24C52 21 60 21 66 25M45 34C52 31 61 31 68 35"/>
            <path class="s" d="M38 66C26 62 18 50 19 38 20 29 31 28 33 37 34 43 38 46 44 46 52 46 54 56 47 59Z"/>
            <path class="s" d="M35 65H71L73 84C73 86.5 72 88 69.5 88H36.5C34 88 33 86.5 33 84Z"/>
            <path class="l" d="M41 76.5H65"/>
          </g>
          <g transform="translate(2 13) scale(.78) rotate(-9 50 50)">
            <path :fill="marble" d="M36 66C31 56 30 44 31 32 32 16 43 9 56 10 71 11 79 22 78 38 77 50 73 58 70 66Z"/>
            <path class="l" d="M46 24C52 21 60 21 66 25M45 34C52 31 61 31 68 35"/>
            <path :fill="marble" d="M38 66C26 62 18 50 19 38 20 29 31 28 33 37 34 43 38 46 44 46 52 46 54 56 47 59Z"/>
            <path class="g" d="M35 65H71L73 84C73 86.5 72 88 69.5 88H36.5C34 88 33 86.5 33 84Z"/>
            <path class="l" d="M41 76.5H65"/>
          </g>
        </g>
      </g>
    </svg>
    <img v-else-if="site?.logoUrl" :src="site.logoUrl" alt="">
    <Icon v-else name="ph:user-duotone" class="avatar__none" />
  </span>
</template>

<style scoped>
.avatar { --size: var(--avatar, 2.25rem); position: relative; flex-shrink: 0; display: block; overflow: hidden; width: var(--size); height: var(--size); border-radius: 50%; background: #14231a; box-shadow: 0 0 0 1px var(--accent); }
.avatar img, .avatar > svg:not(.iconify) { display: block; width: 100%; height: 100%; object-fit: cover; }
.avatar > svg:not(.iconify) { background: radial-gradient(circle at 50% 25%, var(--light), var(--dark) 95%); }
.avatar__none { position: absolute; inset: 0; margin: auto; font-size: calc(var(--size) * 0.55); color: #f3f3f1; }

/* The dark gaps between shapes, in the badge's own colour. */
.art :is(path, circle, rect) { stroke: var(--dark); stroke-width: 1.8; stroke-linejoin: round; }
.art .s { fill: color-mix(in srgb, var(--dark) 72%, #fff); } /* in shade */
.art .g { fill: #d9b472; } /* gold */
.art .d { fill: var(--dark); }
.art .h { fill: #fff; stroke: none; } /* glint on the lens */
.art .l { fill: none; stroke-width: 2; stroke-linecap: round; } /* cut line */
.art .o { fill: none; stroke-width: 2; }
.art .lg { fill: none; stroke: #d9b472; stroke-width: 4.4; stroke-linecap: round; } /* gold line */
.art .tk { fill: none; stroke: #b98a3a; stroke-width: 3.4; stroke-linecap: round; } /* ticks: darker gold on white */
.art .ro { fill: none; stroke-width: 9; } /* the Pilates ring and its dark edge */
.art .r { fill: none; stroke: #d9b472; stroke-width: 5.5; }
</style>
