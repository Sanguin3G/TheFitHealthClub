<script setup lang="ts">
// Seasonal touch over the home page photo, behind the text: peach blossom for Tết, light snow for winter,
// a rose stem for the women's days, a laurel branch for Men's Day, warm light for summer.
// Drawn as fine brass outlines with muted fills, so it belongs with the cove lighting instead of sitting on top of it.
// Decoration only: hidden from screen readers, never clickable.
import type { SeasonTheme } from '~/utils/season'

defineProps<{ theme: SeasonTheme }>()

// Fixed "random" values, so the server and the browser draw the same thing.
const bits = Array.from({ length: 10 }, (_, i) => ({
  left: `${(i * 61.8 + 7) % 100}%`,
  size: 0.5 + ((i * 37) % 10) / 20,
  time: `${17 + ((i * 29) % 11)}s`,
  delay: `${-((i * 47) % 28)}s`,
  sway: `${(i % 2 ? 1 : -1) * (2 + ((i * 13) % 5))}rem`,
}))

const blossoms = [
  { x: 306, y: 58, s: 0.95 }, { x: 250, y: 84, s: 0.8 }, { x: 196, y: 104, s: 0.62 }, { x: 266, y: 140, s: 0.72 }, { x: 332, y: 112, s: 0.66 }, { x: 134, y: 128, s: 0.5 },
]
const peachBuds = [{ x: 62, y: 172 }, { x: 98, y: 153 }, { x: 150, y: 90 }, { x: 214, y: 214 }, { x: 226, y: 42 }, { x: 236, y: 176 }]

// Rose: three rings of petals, then buds and three-part leaves along an arching stem.
const rings = [{ s: 1, r: 0, tone: 'out' }, { s: 0.74, r: 36, tone: 'mid' }, { s: 0.48, r: 12, tone: 'in' }]
const roseBuds = [{ x: 190, y: 70, a: -78, s: 1 }, { x: 330, y: 142, a: 172, s: 0.85 }]
const roseLeaves = [{ x: 330, y: 32, a: -30, s: 0.95 }, { x: 292, y: 56, a: 150, s: 0.9 }, { x: 238, y: 60, a: -20, s: 0.75 }, { x: 329, y: 92, a: 60, s: 0.8 }]
const thorns = [{ x: 346, y: 24, a: -20 }, { x: 308, y: 44, a: 150 }, { x: 262, y: 57, a: 175 }, { x: 327, y: 70, a: 95 }]

const laurel = [
  { x: 362, y: 42, a: -10, s: 0.9 }, { x: 326, y: 55, a: -14, s: 0.9 }, { x: 290, y: 69, a: -18, s: 0.88 }, { x: 254, y: 85, a: -20, s: 0.84 },
  { x: 219, y: 99, a: -20, s: 0.78 }, { x: 186, y: 112, a: -20, s: 0.7 }, { x: 156, y: 124, a: -24, s: 0.62 },
]
const berries = [{ x: 308, y: 74 }, { x: 271, y: 64 }, { x: 236, y: 103 }, { x: 202, y: 95 }]
</script>

<template>
  <div class="season" :class="`season--${theme}`" aria-hidden="true">
    <svg v-if="theme === 'tet'" class="season__branch" viewBox="0 0 360 240">
      <g class="season__stem">
        <path d="M362 40C318 60 286 66 250 84S170 112 134 128 84 160 58 174" stroke-width="3" />
        <path d="M288 68C280 100 274 122 266 140S230 186 214 214" stroke-width="2" />
        <path d="M212 99C206 84 214 58 226 42M168 114C158 104 152 96 150 90M362 92C350 100 342 104 332 112" stroke-width="1.5" />
      </g>
      <circle v-for="b in peachBuds" :key="b.x" :cx="b.x" :cy="b.y" r="4" class="season__petal" />
      <g v-for="b in blossoms" :key="b.x" :transform="`translate(${b.x} ${b.y}) scale(${b.s}) rotate(${b.x})`">
        <path v-for="n in 5" :key="n" :transform="`rotate(${n * 72})`" d="M0-2C-12-8-13-22-4-25Q0-22 4-25C13-22 12-8 0-2Z" class="season__petal" />
        <g v-for="n in 5" :key="`s${n}`" :transform="`rotate(${n * 72 + 36})`"><path d="M0 0V-9" class="season__fine" /><circle cy="-10" r="1.1" class="season__gold" /></g>
        <circle r="2.4" class="season__gold" />
      </g>
    </svg>

    <svg v-else-if="theme === 'women'" class="season__branch" viewBox="0 0 360 240">
      <g class="season__stem">
        <path d="M364 16C326 32 288 58 262 104" stroke-width="2.4" />
        <path d="M300 50C264 52 228 56 190 70M328 34C322 66 326 104 330 142" stroke-width="1.7" />
      </g>
      <path v-for="t in thorns" :key="t.x" :transform="`translate(${t.x} ${t.y}) rotate(${t.a})`" d="M-2.5 0L1-7 2.5 0Z" class="season__leaf" />
      <g v-for="l in roseLeaves" :key="l.x" :transform="`translate(${l.x} ${l.y}) rotate(${l.a}) scale(${l.s})`">
        <path d="M0 0V-16" class="season__fine" />
        <g v-for="p in [{ a: 0, y: -14, s: 1 }, { a: 62, y: -10, s: 0.8 }, { a: -62, y: -10, s: 0.8 }]" :key="p.a" :transform="`translate(0 ${p.y}) rotate(${p.a}) scale(${p.s})`">
          <path d="M0 0C-9-6-10-17 0-29 10-17 9-6 0 0Z" class="season__leaf" />
          <path d="M0 0V-24M0-9L-5-13M0-9L5-13M0-15L-4-19M0-15L4-19" class="season__fine" />
        </g>
      </g>
      <g v-for="b in roseBuds" :key="b.x" :transform="`translate(${b.x} ${b.y}) rotate(${b.a}) scale(${b.s})`">
        <path d="M0 0C-11-3-12-17-2-27 1-29 3-28 5-25 12-16 10-3 0 0Z" class="season__rose--mid" />
        <path d="M-2-27C-1-18 3-10 8-5M5-25C1-22-1-19-1-16" class="season__fine" />
        <path d="M0 2C-7 0-12-6-13-14-7-11-2-7 0 2 2-7 7-11 13-14 12-6 7 0 0 2Z" class="season__leaf" />
      </g>
      <g transform="translate(254 118)">
        <g v-for="g in rings" :key="g.tone" :transform="`rotate(${g.r}) scale(${g.s})`">
          <path v-for="n in 5" :key="n" :transform="`rotate(${n * 72})`" d="M0 0C-22-6-25-27-9-34Q-1-37 1-33 5-37 11-33C24-25 20-6 0 0Z" :class="`season__rose--${g.tone}`" />
        </g>
        <path d="M-7 3A8 8 0 1 1 6 5M-4 2A4.5 4.5 0 1 1 3.5 3.5M-1 1A1.8 1.8 0 1 1 1.5 1" class="season__fine" />
      </g>
    </svg>

    <svg v-else-if="theme === 'men'" class="season__branch" viewBox="0 0 360 240">
      <path class="season__stem" d="M364 40C318 58 286 70 250 86S170 116 126 138" stroke-width="2.2" />
      <g v-for="l in laurel" :key="l.x" :transform="`translate(${l.x} ${l.y}) rotate(${l.a}) scale(${l.s})`">
        <g v-for="side in [36, -36]" :key="side" :transform="`rotate(${side})`">
          <path d="M0 0C-14-13-36-13-56 0-36 13-14 13 0 0Z" class="season__leaf" />
          <path d="M-4 0H-48M-16 0L-23-6M-16 0L-23 6M-28 0L-35-5M-28 0L-35 5" class="season__fine" />
        </g>
      </g>
      <path transform="translate(126 138) rotate(-28) scale(0.6)" d="M0 0C-14-13-36-13-56 0-36 13-14 13 0 0Z" class="season__leaf" />
      <circle v-for="b in berries" :key="b.x" :cx="b.x" :cy="b.y" r="4" class="season__gold" />
    </svg>

    <span
      v-for="(b, i) in bits"
      :key="i"
      class="season__bit"
      :style="{ 'left': b.left, '--size': b.size, '--sway': b.sway, 'animationDuration': b.time, 'animationDelay': b.delay }"
    />
  </div>
</template>

<style scoped>
.season { position: absolute; inset: 0; z-index: -1; overflow: hidden; pointer-events: none; --line-gold: #d0ab70; }

.season__branch {
  position: absolute; top: 0; right: 0; width: clamp(9.5rem, 24vw, 19rem); opacity: 0.82;
  transform-origin: 100% 15%; animation: season-sway 11s ease-in-out infinite alternate;
}
.season__branch { stroke: var(--line-gold); stroke-width: 1; stroke-linejoin: round; } /* stems set their own width in the drawing */
.season__stem { fill: none; stroke: #a98a58; stroke-linecap: round; }
.season__fine { fill: none; stroke-width: 0.8; stroke-linecap: round; opacity: 0.75; }
.season__petal { fill: #a65f6d; }
.season__leaf { fill: #33503f; }
.season__gold { fill: var(--line-gold); }
.season__rose--out { fill: #7c3f4c; }
.season__rose--mid { fill: #914c5a; }
.season__rose--in { fill: #a65f6d; }

.season__bit {
  position: absolute; top: 0; width: calc(var(--size) * 0.7rem); height: calc(var(--size) * 0.7rem); opacity: 0;
  background: #c98593; border-radius: 80% 10% 70% 30%;
  animation: season-fall linear infinite;
}
.season--men .season__bit { background: #6f8f79; border-radius: 100% 0; }
.season--men .season__bit:nth-of-type(3n) { background: var(--line-gold); }
.season--winter .season__bit { background: #fff; border-radius: 50%; width: calc(var(--size) * 0.5rem); height: calc(var(--size) * 0.5rem); filter: blur(0.6px); }
.season--winter { background: linear-gradient(180deg, rgb(150 185 215 / 0.16), transparent 55%); }

/* Summer: sunlight from the corner and a little dust floating up in it. */
.season--summer { background: radial-gradient(75% 90% at 100% 0, rgb(255 196 92 / 0.42), rgb(255 170 80 / 0.12) 45%, transparent 70%); }
.season--summer .season__bit { top: auto; bottom: 0; background: #ffdf9e; border-radius: 50%; width: calc(var(--size) * 0.35rem); height: calc(var(--size) * 0.35rem); animation-name: season-rise; }

/* Hero heights vary, so the fall is measured in screen heights and clipped by the hero. */
@keyframes season-fall {
  from { opacity: 0; transform: translate3d(0, -1rem, 0) rotate(0); }
  12% { opacity: 0.55; }
  70% { opacity: 0.4; }
  to { opacity: 0; transform: translate3d(var(--sway), 80vh, 0) rotate(320deg); }
}
@keyframes season-rise {
  from { opacity: 0; transform: translate3d(0, 0, 0); }
  25%, 65% { opacity: 0.6; }
  to { opacity: 0; transform: translate3d(var(--sway), -70vh, 0); }
}
@keyframes season-sway { from { transform: rotate(-0.8deg); } to { transform: rotate(1deg); } }

/* Fewer pieces on phones: calmer behind the headline, and easier on the battery. */
@media (max-width: 767px) { .season__bit:nth-of-type(2n) { display: none; } }
@media (prefers-reduced-motion: reduce) {
  .season__bit { display: none; }
  .season__branch { animation: none; }
}
</style>
