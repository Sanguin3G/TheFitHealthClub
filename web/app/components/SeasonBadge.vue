<script setup lang="ts">
// Something seasonal for the logo to wear: a hat sits on its head, a wreath frames it, a lotus holds it.
// Drawn over the round logo (radius 18, centre 0,0); the owner's logo itself is never changed.
import type { SeasonKey } from '~/types/site'
import type { SeasonTheme } from '~/utils/season'

const props = defineProps<{ theme: SeasonTheme, season: SeasonKey }>()
// 30/4 and 2/9: it wears a nón lá and waves the flag. Giỗ Tổ is a commemoration, so it has a quiet lotus instead.
const waving = computed(() => props.theme === 'national' && props.season !== 'hungvuong')

const arc = (deg: number, r = 18.5) => ({ x: Math.cos(deg * Math.PI / 180) * r, y: Math.sin(deg * Math.PI / 180) * r })
const wreath = [100, 122, 144, 166, 188, 210].map((a, i) => ({ ...arc(a), a: a + 90, s: 1 - i * 0.07 }))
const blossoms = [{ ...arc(-2), s: 0.92 }, { ...arc(33), s: 0.72 }]
const leaves = [{ a: -82, s: 0.68, c: '#8f3426' }, { a: 34, s: 0.76, c: '#b5402f' }]
const lotus = [{ a: -68, s: 0.85, c: '#cf7f94' }, { a: 68, s: 0.85, c: '#cf7f94' }, { a: -36, s: 0.95, c: '#dc93a5' }, { a: 36, s: 0.95, c: '#dc93a5' }, { a: 0, s: 1, c: '#eab1be' }]
</script>

<template>
  <svg class="badge" :class="{ 'badge--waving': waving }" viewBox="-18 -18 36 36" aria-hidden="true">
    <!-- Santa hat, worn slightly tilted -->
    <g v-if="theme === 'noel'" transform="rotate(14)">
      <path d="M-12.500-14.500C-11-24-4-29 4-28.500 11-28 16-23 18-16.500 13.500-20.500 11-20.500 10.500-19.500 11.500-18 12-16.500 12-14.500Z" fill="#a5322e" />
      <path d="M-14-14.500Q0-21 14-14.500" class="fur" />
      <circle cx="18.500" cy="-15" r="2.700" fill="#f4efe4" stroke="none" />
    </g>
    <!-- Nón lá -->
    <g v-else-if="theme === 'summer' || waving" :transform="waving ? 'rotate(7)' : 'rotate(-9)'">
      <path d="M0-29.500L18-14Q0-9.500-18-14Z" fill="#dcc08a" />
      <path d="M-5.500-24.700Q0-23.400 5.500-24.700M-11.500-19.600Q0-16.800 11.500-19.600" class="thin" />
      <path d="M0-29.500L-7-12.300M0-29.500L7-12.300M0-29.500V-11.700" class="thin" opacity="0.5" />
    </g>
    <!-- Bow tied at the top -->
    <g v-else-if="theme === 'women'" transform="rotate(-24) translate(0 -19.500) scale(0.86)">
      <path d="M-1 1L-6 9-3 8.500-1.500 11 1 2ZM1 1L6 9 3 8.500 1.500 11-1 2Z" fill="#b06373" />
      <path d="M0 0C-4-7-12-6.500-11.500-.5-11 4.500-4 4 0 0ZM0 0C4-7 12-6.500 11.500-.5 11 4.500 4 4 0 0Z" fill="#c4788a" />
      <rect x="-2.200" y="-2.600" width="4.400" height="5.200" rx="1.500" fill="#b06373" />
    </g>
    <!-- Laurel wreath, open at the top -->
    <g v-else-if="theme === 'men'">
      <g v-for="side in [1, -1]" :key="side" :transform="`scale(${side} 1)`">
        <path d="M0 18.500A18.500 18.500 0 0 1-16-9.200" class="thin" />
        <g v-for="l in wreath" :key="l.a" :transform="`translate(${l.x} ${l.y}) rotate(${l.a}) scale(${l.s})`">
          <path d="M0 0C1-4 5-5.500 9-4 7-.8 3.500 1 0 0ZM0 0C2 1.500 5 3.500 8 2 6-.8 3 -1 0 0Z" fill="#5d8a6e" />
        </g>
      </g>
      <circle cy="18.500" r="1.900" fill="#e2c48d" stroke="none" />
    </g>
    <!-- Peach twig along the rim, with a lucky envelope hanging from it -->
    <g v-else-if="theme === 'tet'">
      <path d="M2 18.400A18.500 18.500 0 0 0 16.300-9M17-7L20-11" fill="none" stroke="#a98a58" stroke-width="1.500" />
      <path d="M8 16.700V19" class="thin" /><rect x="4.300" y="19" width="7.400" height="9.500" rx="0.800" fill="#a5322e" /><path d="M4.300 19.300L8 22.200 11.700 19.300" class="thin" /><circle cx="8" cy="25" r="1.100" fill="#e8c27a" stroke="none" />
      <g v-for="b in blossoms" :key="b.s" :transform="`translate(${b.x} ${b.y}) scale(${b.s})`">
        <path v-for="n in 5" :key="n" :transform="`rotate(${n * 72})`" d="M0-.5C-3.500-2-3.500-5.500-1-6Q0-5 1-6C3.500-5.500 3.500-2 0-.5Z" fill="#d98a9a" />
        <circle r="1.300" fill="#e8c27a" stroke="none" />
      </g>
    </g>
    <!-- Lotus resting against the lower edge, with a leaf on each side -->
    <g v-else-if="theme === 'national'" transform="translate(0 21)">
      <path d="M-3 1C-8-3.500-15-4-20-1-15 4-8 4.500-3 1ZM3 1C8-3.500 15-4 20-1 15 4 8 4.500 3 1Z" fill="#4f7d5e" />
      <path v-for="p in lotus" :key="p.a" d="M0 2C-5-1-5-7 0-12.500 5-7 5-1 0 2Z" :transform="`rotate(${p.a}) scale(${p.s})`" :fill="p.c" />
    </g>
    <!-- Party hat -->
    <g v-else-if="theme === 'newyear'" transform="rotate(16)">
      <path d="M-8.500-14.800L0-27.500 8.500-14.800Q0-11.400-8.500-14.800Z" fill="#2f5d4b" />
      <path d="M-6-18.500Q0-15.800 6-18.500M-3.500-22.300Q0-20.600 3.500-22.300" fill="none" stroke-width="1.500" />
      <circle cy="-27.800" r="2" fill="#e2c48d" stroke="none" />
    </g>
    <!-- Two red bàng leaves caught on the rim -->
    <g v-else>
      <g v-for="l in leaves" :key="l.a" :transform="`translate(14 19.500) rotate(${l.a}) scale(${l.s})`">
        <path d="M0 1C-2.500-1.500-7-7-6-12.500-5-17-1.500-18 0-19.500 1.500-18 5-17 6-12.500 7-7 2.500-1.500 0 1Z" :fill="l.c" />
        <path d="M0 3V-16.500M0-4L-3.600-8M0-4L3.600-8M0-9L-3.600-12.800M0-9L3.600-12.800" class="thin" opacity="0.7" />
      </g>
    </g>
    <!-- Raised arm with the flag: official 2:3 proportions, colours and star, held upright and never covered -->
    <g v-if="waving">
      <g class="wave">
        <path d="M-20.500 6L-20.500-23" stroke="#d9c39a" stroke-width="1.200" />
        <rect x="-37" y="-22.500" width="16.500" height="11" fill="#da251d" stroke="none" />
        <polygon points="0,-1 .2245,-.309 .9511,-.309 .3633,.118 .5878,.809 0,.382 -.5878,.809 -.3633,.118 -.9511,-.309 -.2245,-.309" transform="translate(-28.750 -17) scale(3.300)" fill="#ffff00" stroke="none" />
      </g>
      <path d="M-15.500 9.500Q-19.500 8-20.500 2.500" fill="none" stroke-width="2.200" /><circle cx="-20.500" cy="2" r="2" fill="#e2c48d" stroke="none" />
    </g>
  </svg>
</template>

<style scoped>
.badge { position: absolute; inset: 0; width: 100%; height: 100%; overflow: visible; stroke: #e2c48d; stroke-width: 0.7; stroke-linejoin: round; stroke-linecap: round; filter: drop-shadow(0 1px 1.5px rgb(0 0 0 / 0.4)); pointer-events: none; }
.thin { fill: none; stroke-width: 0.6; }
.fur { fill: none; stroke: #f4efe4; stroke-width: 4.2; }
/* Phones: room on the left, so the flag is never cut off by the edge of the screen. */
@media (max-width: 1199px) { :global(.header__badge:has(.badge--waving)) { margin-left: 0.9rem; } }
/* Waved from the hand, a few cheerful swings and then a rest. */
.wave { transform-origin: -20.5px 2px; animation: badge-wave 5s ease-in-out infinite; }
@keyframes badge-wave { 0%, 50%, 100% { transform: rotate(0); } 8%, 24%, 40% { transform: rotate(-9deg); } 16%, 32% { transform: rotate(7deg); } }
@media (prefers-reduced-motion: reduce) { .wave { animation: none; } }
</style>
