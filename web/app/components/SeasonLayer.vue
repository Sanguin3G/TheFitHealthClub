<script setup lang="ts">
// Seasonal touch in the top right corner of the home page photo, behind the text, one piece per season.
// National symbols and the flowers are real artwork (artists and licences: assets/season/CREDITS.md); the rest is drawn here.
// Northern Vietnam's winter has no snow: fallen red bàng leaves, mist and drizzle. Snow is for Christmas only.
// Decoration only: hidden from screen readers, never clickable.
import type { SeasonKey } from '~/types/site'
import type { SeasonTheme } from '~/utils/season'
import bang from '~/assets/season/bang.webp'
import chimlac from '~/assets/season/chimlac.webp'
import cobay1 from '~/assets/season/cobay1.webp'
import cobay2 from '~/assets/season/cobay2.webp'
import cotco from '~/assets/season/cotco.webp'
import dao from '~/assets/season/dao.webp'
import hong from '~/assets/season/hong.webp'
import lua from '~/assets/season/lua.webp'
import nguyetque from '~/assets/season/nguyetque.webp'
import nike from '~/assets/season/nike.webp'
import phuong from '~/assets/season/phuong.webp'
import thong from '~/assets/season/thong.webp'
import trongdong from '~/assets/season/trongdong.webp'

const props = withDefaults(defineProps<{ theme: SeasonTheme, season: SeasonKey, falling?: boolean }>(), { falling: true })

// The three national days are different occasions, so each has its own picture, all heritage and nature and nothing political:
// - Giỗ Tổ, a commemoration: the Đông Sơn bronze drum and its Lạc birds, from the time of the Hùng kings
// - 30/4 and 1/5, peace, reunion and work: ripe rice and white egrets, the "con cò bay lả bay la" of the folk song
// - Quốc khánh, the main celebration: fireworks over Cột cờ Hà Nội, the 1812 flag tower beside Ba Đình (a photo, not a drawing)
const plate = computed(() => ({
  tet: dao, women: hong, men: nguyetque, summer: phuong, noel: thong, winter: bang,
  national: { hungvuong: trongdong, april30: lua, quockhanh: cotco }[props.season as 'hungvuong' | 'april30' | 'quockhanh'],
} as Partial<Record<SeasonTheme, string>>)[props.theme])
const birds = computed(() => ({ hungvuong: [chimlac, chimlac, chimlac], april30: [cobay1, cobay2] } as Partial<Record<SeasonKey, string[]>>)[props.season] ?? [])

/** One firework: rays of alternating length, each ending in a spark. */
function burst(x: number, y: number, size: number, rays: number) {
  return Array.from({ length: rays }, (_, i) => {
    const angle = (i / rays) * 2 * Math.PI
    const at = (d: number) => ({ x: +(x + Math.cos(angle) * size * d).toFixed(1), y: +(y + Math.sin(angle) * size * d + size * 0.1 * d * d).toFixed(1) })
    return { from: at(i % 2 ? 0.46 : 0.36), to: at(i % 2 ? 0.72 : 0.95), spark: at(i % 2 ? 0.8 : 1.05) }
  })
}
const fireworks = [
  { rays: burst(300, 74, 58, 24), c: '#e8c27a' }, { rays: burst(150, 128, 38, 18), c: '#d98a7a' }, { rays: burst(104, 44, 40, 16), c: '#f0dcae' },
]

// Fixed "random" values, so the server and the browser draw the same thing.
const bits = computed(() => Array.from({ length: props.season === 'summer' ? 4 : props.theme === 'winter' ? 7 : 9 }, (_, i) => ({
  'left': `${(i * 61.8 + 9) % 100}%`,
  '--size': 0.5 + ((i * 37) % 10) / 20,
  '--sway': `${(i % 2 ? 1 : -1) * (1 + ((i * 13) % 4) / 2)}rem`,
  'animationDuration': props.theme === 'winter' ? `${2.6 + ((i * 29) % 11) / 8}s` : `${11 + ((i * 29) % 9)}s`,
  'animationDelay': props.theme === 'winter' ? `${-((i * 47) % 40) / 10}s` : `${-((i * 47) % 20)}s`,
})))

</script>

<template>
  <div class="season" :class="[`season--${theme}`, `season--${season}`]" aria-hidden="true">
    <div class="season__corner">
      <!-- First, so the pieces fall behind the artwork -->
      <div v-if="falling" class="season__fall">
        <span v-for="(b, i) in bits" :key="i" class="season__bit" :style="b" />
      </div>
      <div class="season__art">
        <svg v-if="season === 'quockhanh'" class="season__drawing season__fireworks" viewBox="0 0 360 180">
          <g v-for="(f, i) in fireworks" :key="i" class="burst" :style="{ animationDelay: `${i * 1.3}s` }" :stroke="f.c" :fill="f.c">
            <template v-for="(ray, n) in f.rays" :key="n">
              <path :d="`M${ray.from.x} ${ray.from.y}L${ray.to.x} ${ray.to.y}`" /><circle :cx="ray.spark.x" :cy="ray.spark.y" r="1.600" stroke="none" />
            </template>
          </g>
        </svg>
        <img v-for="(b, i) in birds" :key="i" :src="b" alt="" :class="`season__bird season__bird--${i + 1}`" decoding="async">
        <!-- A Greek gold seal with Nike, goddess of victory, hung from the laurel like a medal -->
        <svg v-if="theme === 'men'" class="season__medal" viewBox="-24 0 48 88">
          <path d="M-11 0L-3.500 34H3.500L-3 0ZM11 0L3.500 34H-3.500L3 0Z" class="blue" /><circle cy="37" r="3.200" fill="none" stroke-width="1.400" />
          <image :href="nike" x="-21" y="39.500" width="42" height="47.100" />
        </svg>
        <img v-if="plate" :src="plate" alt="" class="season__plate" decoding="async">
        <!-- Two glass baubles on the pine, in the plate's own coordinates -->
        <svg v-if="theme === 'noel'" class="season__baubles" viewBox="0 0 640 460">
          <defs>
            <radialGradient id="glass-red" cx="0.34" cy="0.28" r="0.8"><stop offset="0" stop-color="#f3a79a" /><stop offset="0.22" stop-color="#b8352d" /><stop offset="0.7" stop-color="#7a1a18" /><stop offset="1" stop-color="#a8483a" /></radialGradient>
            <radialGradient id="glass-gold" cx="0.34" cy="0.28" r="0.8"><stop offset="0" stop-color="#fff3cf" /><stop offset="0.22" stop-color="#d9a94f" /><stop offset="0.7" stop-color="#8a5f22" /><stop offset="1" stop-color="#c9964a" /></radialGradient>
          </defs>
          <g v-for="b in [{ x: 300, y: 330, c: 'red', r: 33 }, { x: 402, y: 288, c: 'gold', r: 26 }]" :key="b.c" :transform="`translate(${b.x} ${b.y})`">
            <g class="hang">
              <path d="M0 0V44" fill="none" /><rect x="-6" y="42" width="12" height="9" rx="2" fill="#c9a25c" /><circle :cy="49 + b.r" :r="b.r" :fill="`url(#glass-${b.c})`" stroke="none" />
            </g>
          </g>
        </svg>
        <!-- Lucky envelope hung from the peach branch -->
        <svg v-if="theme === 'tet'" class="season__envelope" viewBox="-16 0 32 74">
          <path d="M0 0V22" class="fine" /><rect x="-14" y="22" width="28" height="42" rx="2" class="red" /><path d="M-14 23L0 36 14 23" class="fine" />
          <circle v-for="n in 5" :key="n" :transform="`rotate(${n * 72} 0 48)`" cx="0" cy="44.400" r="2.500" class="gold" />
          <path d="M0 64V73" class="fine" />
        </svg>
      </div>
    </div>
  </div>
</template>

<style scoped>
.season { position: absolute; inset: 0; z-index: -1; overflow: hidden; pointer-events: none; }

/* Everything stays in this corner, falling pieces included; nothing drifts behind the headline. */
.season__corner { position: absolute; top: 0; right: 0; width: clamp(9.5rem, 24vw, 19rem); }
.season__art { position: relative; opacity: 0.88; transform-origin: 100% 15%; animation: season-sway 11s ease-in-out infinite alternate; }
.season__plate { display: block; width: 88%; margin: 0.6rem -0.4rem 0 auto; filter: drop-shadow(0 4px 8px rgb(0 0 0 / 0.35)); }
.season--women .season__plate { width: 78%; }
/* Giỗ Tổ: quiet and half out of the corner, the birds flying one behind another. */
.season--hungvuong .season__plate { width: 66%; margin: -8% -14% 0 auto; opacity: 0.68; }
.season__bird { position: absolute; }
.season--hungvuong .season__bird--1 { top: 34%; left: 6%; width: 28%; }
.season--hungvuong .season__bird--2 { top: 60%; left: -6%; width: 23%; }
.season--hungvuong .season__bird--3 { top: 80%; left: 14%; width: 19%; }
/* 30/4 and 1/5: ripe rice leaning in, two egrets flying low past it. */
.season--april30 .season__plate { width: 80%; margin: 0.4rem -0.8rem 0 auto; }
.season--april30 .season__bird--1 { top: 66%; left: 56%; width: 31%; }
.season--april30 .season__bird--2 { top: 104%; left: 26%; width: 23%; }
.season--quockhanh .season__art { opacity: 1; }
/* Quốc khánh: fireworks behind the tower. */
.season__fireworks { position: absolute; inset: 0.6rem 0 auto auto; overflow: visible; }
.season--quockhanh .season__plate { position: relative; width: 74%; margin: 1.4rem -0.8rem 0 auto; }
.burst path { stroke-width: 1.3; stroke-linecap: round; }
.burst { transform-box: fill-box; transform-origin: center; animation: season-burst 7s ease-in-out infinite; }
.season--noel .season__plate { width: 88%; margin: 0.5rem -0.6rem 0 auto; }
.season__baubles { position: absolute; top: 0.5rem; right: -0.6rem; width: 88%; overflow: visible; stroke: #d0ab70; stroke-width: 1.6; }
.hang { transform-box: fill-box; transform-origin: 50% 0; animation: season-swing 5s ease-in-out infinite alternate; }
/* Summer and winter are weather, not celebrations, and stay up for weeks: smaller and softer than the holidays. */
.season--winter .season__plate { width: 46%; margin: 1.4rem 1.2rem 0 auto; opacity: 0.92; animation: season-swing 7s ease-in-out infinite alternate; }
.season--summer .season__plate { width: 64%; opacity: 0.85; }
.season__drawing { display: block; width: 100%; stroke: #d0ab70; stroke-width: 1; stroke-linejoin: round; }
.season__envelope { position: absolute; top: 58%; left: 50%; width: 9%; stroke: #d0ab70; stroke-width: 1; transform-origin: 50% 0; animation: season-swing 5s ease-in-out infinite alternate; }
.season--men .season__plate { position: relative; width: 92%; margin-right: -0.8rem; }
.season__medal { position: absolute; top: 63%; left: 43%; width: 23%; stroke: #d0ab70; stroke-width: 0.8; transform-origin: 50% 0; animation: season-swing 5s ease-in-out infinite alternate; filter: drop-shadow(0 3px 5px rgb(0 0 0 / 0.4)); }
.fine { fill: none; stroke-width: 0.8; stroke-linecap: round; opacity: 0.75; }
.gold { fill: #d0ab70; }
.red { fill: #8a302d; }
.blue { fill: #2c4d63; }

.season__fall {
  position: absolute; top: 0; right: 0; width: 125%; height: 21rem; overflow: hidden;
  mask-image: linear-gradient(90deg, transparent, #000 30%);
}
.season__bit {
  position: absolute; top: 0; width: calc(var(--size) * 0.7rem); height: calc(var(--size) * 0.7rem); opacity: 0;
  background: #c98593; border-radius: 80% 10% 70% 30%;
  animation: season-fall linear infinite;
}
.season--quockhanh .season__bit { background: #f0cf82; border-radius: 50%; width: calc(var(--size) * 0.3rem); height: calc(var(--size) * 0.3rem); }
.season--april30 .season__bit { background: #d9b45f; border-radius: 60% 40%; width: calc(var(--size) * 0.35rem); }
.season--men .season__bit { background: #6f8f79; border-radius: 100% 0; }
.season--men .season__bit:nth-of-type(3n) { background: var(--line-gold); }
.season--summer .season__bit { background: #c4553a; }
.season--noel .season__bit { background: #fff; border-radius: 50%; width: calc(var(--size) * 0.45rem); height: calc(var(--size) * 0.45rem); filter: blur(0.5px); }
/* Mưa phùn: hair-thin and slightly slanted, more felt than seen. */
.season--winter .season__bit { width: 1px; height: calc(var(--size) * 1.3rem); border-radius: 0; background: linear-gradient(180deg, transparent, rgb(205 220 230 / 0.75)); animation-name: season-drizzle; }

/* Light in the corner: cold mist in winter, sun in summer. */
.season--winter { background: radial-gradient(60% 75% at 100% 0, rgb(168 190 204 / 0.26), rgb(168 190 204 / 0.08) 55%, transparent 80%); }
.season--summer { background: radial-gradient(55% 75% at 100% 0, rgb(255 196 92 / 0.34), rgb(255 170 80 / 0.1) 45%, transparent 72%); }

@keyframes season-fall {
  from { opacity: 0; transform: translate3d(0, -1rem, 0) rotate(0); }
  15% { opacity: 0.6; }
  65% { opacity: 0.45; }
  to { opacity: 0; transform: translate3d(var(--sway), 20rem, 0) rotate(300deg); }
}
@keyframes season-drizzle {
  from { opacity: 0; transform: rotate(8deg) translate3d(0, -1rem, 0); }
  20%, 60% { opacity: 0.5; }
  to { opacity: 0; transform: rotate(8deg) translate3d(0, 18rem, 0); }
}
/* Fireworks breathe slowly instead of flashing. */
@keyframes season-burst { 0%, 100% { opacity: 0.55; transform: scale(0.94); } 50% { opacity: 1; transform: scale(1.03); } }
@keyframes season-sway { from { transform: rotate(-0.8deg); } to { transform: rotate(1deg); } }
@keyframes season-swing { from { transform: rotate(-3deg); } to { transform: rotate(3deg); } }

/* Fewer pieces on phones: calmer, and easier on the battery. */
@media (max-width: 767px) { .season__fall { height: 13rem; } .season__bit:nth-of-type(2n) { display: none; } }
@media (prefers-reduced-motion: reduce) {
  .season__fall { display: none; }
  .season__art, .season__envelope, .season__medal, .season--winter .season__plate, .hang, .burst { animation: none; }
}
</style>
