<script setup lang="ts">
import type { AdminMedia, StoredImage } from '~/types/admin'
import type { HeroFocus, HeroSlide } from '~/types/site'

// Homepage cover photos. One photo = a still cover; two or more = a slow slideshow.
// Saved with the rest of the page (the bar at the bottom).
const slides = defineModel<HeroSlide[]>({ required: true })
const seconds = defineModel<number>('seconds', { required: true })

const MAX = 8
const RECOMMENDED_SECONDS = 6
const api = useAdminApi()
const showMore = ref(false)

const focusOptions: { label: string, value: HeroFocus }[] = [
  { label: 'Giữ phần bên trái', value: 'left' },
  { label: 'Giữ phần giữa', value: 'center' },
  { label: 'Giữ phần bên phải', value: 'right' },
]

// Real size of each photo, read when its preview loads, to warn about small or portrait photos.
const sizes = ref<Record<string, { w: number, h: number }>>({})
function measure(url: string, e: Event) {
  const img = e.target as HTMLImageElement
  sizes.value = { ...sizes.value, [url]: { w: img.naturalWidth, h: img.naturalHeight } }
}
function warning(url: string) {
  const size = sizes.value[url]
  if (!size) return ''
  if (size.h > size.w) return 'Ảnh dọc: trên máy tính sẽ bị cắt mất nhiều. Nên dùng ảnh ngang.'
  if (size.w < 1600) return `Ảnh hơi nhỏ (${size.w}px): trên màn hình lớn có thể bị mờ. Nên từ 1600px trở lên.`
  return ''
}

function add(url: string) {
  if (slides.value.length >= MAX || slides.value.some(s => s.url === url)) return
  slides.value = [...slides.value, { url, focus: 'left' }]
}
const onUploaded = (image: StoredImage) => add(image.url)
function remove(i: number) { slides.value = slides.value.filter((_, k) => k !== i) }
function move(i: number, by: -1 | 1) {
  const list = [...slides.value]
  const [item] = list.splice(i, 1)
  list.splice(i + by, 0, item!)
  slides.value = list
}

// Pick from the photos already in Thư viện ảnh.
const picking = ref(false)
const library = ref<AdminMedia[]>([])
const loadingLibrary = ref(false)
async function openLibrary() {
  picking.value = true
  if (library.value.length) return
  loadingLibrary.value = true
  try { library.value = (await api.get<AdminMedia[]>('media')).filter(m => m.width >= m.height) }
  finally { loadingLibrary.value = false }
}
const chosen = (url: string) => slides.value.some(s => s.url === url)
function toggle(url: string) {
  if (chosen(url)) slides.value = slides.value.filter(s => s.url !== url)
  else add(url)
}

const status = computed(() =>
  slides.value.length === 0
    ? 'Chưa có ảnh: trang chủ hiện nền tối với chữ.'
    : slides.value.length === 1
      ? 'Có 1 ảnh: hiện đứng yên. Thêm ảnh thứ 2 để tự chuyển ảnh.'
      : `Có ${slides.value.length} ảnh: tự chuyển mỗi ${seconds.value} giây.`)
</script>

<template>
  <div class="hs">
    <div class="hs__head">
      <div>
        <h3>Ảnh bìa trang chủ</h3>
        <p class="muted">{{ status }}</p>
      </div>
    </div>

    <details class="hs__tips">
      <summary><Icon name="ph:lightbulb-duotone" /> Cách chọn ảnh bìa đẹp <span class="hs__more"><span class="hs__show">Xem gợi ý</span><span class="hs__hide">Thu gọn</span> <Icon name="ph:caret-down" class="hs__caret" /></span></summary>
      <ul>
        <li><strong>Ảnh ngang, rõ nét</strong>, rộng từ 1600px trở lên (ảnh chụp bằng điện thoại đời mới là đủ).</li>
        <li><strong>Bên trái ảnh nên thoáng</strong> (tường, sàn, khoảng trống) vì chữ và nút nằm ở đó.</li>
        <li><strong>Ánh sáng và màu gần giống nhau</strong> giữa các ảnh để chuyển ảnh nhẹ nhàng.</li>
        <li><strong>3 đến 5 ảnh là đẹp nhất.</strong> Ảnh đầu tiên hiện ngay khi mở trang, nên đặt ảnh đẹp nhất lên đầu.</li>
        <li>Ảnh có khách tập: chỉ dùng khi họ đã đồng ý.</li>
      </ul>
    </details>

    <ol v-if="slides.length" class="hs__list">
      <li v-for="(slide, i) in slides" :key="slide.url" class="hs__item">
        <div class="hs__thumb">
          <img :src="slide.url" alt="" :style="{ objectPosition: slide.focus === 'left' ? '35% 30%' : slide.focus === 'right' ? '65% 30%' : '50% 30%' }" @load="measure(slide.url, $event)">
          <span class="hs__num">{{ i + 1 }}</span>
        </div>
        <div class="hs__body">
          <p class="hs__label">{{ i === 0 ? 'Ảnh đầu tiên (hiện ngay khi mở trang)' : `Ảnh ${i + 1}` }}</p>
          <PSelect v-model="slide.focus" :options="focusOptions" option-label="label" option-value="value" size="small" class="hs__focus" aria-label="Phần ảnh luôn được giữ khi màn hình cắt ảnh" />
          <p v-if="warning(slide.url)" class="hs__warn"><Icon name="ph:warning-duotone" /> {{ warning(slide.url) }}</p>
        </div>
        <div class="hs__actions">
          <PButton v-tooltip.left="'Đưa lên trước'" severity="secondary" text size="small" aria-label="Đưa lên trước" :disabled="i === 0" @click="move(i, -1)"><Icon name="ph:arrow-up" /></PButton>
          <PButton v-tooltip.left="'Đưa xuống sau'" severity="secondary" text size="small" aria-label="Đưa xuống sau" :disabled="i === slides.length - 1" @click="move(i, 1)"><Icon name="ph:arrow-down" /></PButton>
          <PButton v-tooltip.left="'Bỏ ảnh này'" severity="secondary" text size="small" aria-label="Bỏ ảnh này" @click="remove(i)"><Icon name="ph:x" /></PButton>
        </div>
      </li>
    </ol>

    <div v-if="slides.length < MAX" class="hs__add">
      <DropZone multiple compact :label="slides.length ? 'Kéo thêm ảnh vào đây (chọn được nhiều ảnh)' : 'Kéo ảnh vào đây hoặc bấm để chọn (chọn được nhiều ảnh)'" @uploaded="onUploaded" />
      <PButton label="Chọn từ Thư viện ảnh" severity="secondary" outlined size="small" @click="openLibrary"><template #icon><Icon name="ph:images-duotone" /></template></PButton>
    </div>
    <p v-else class="muted">Đã đủ {{ MAX }} ảnh. Bỏ bớt một ảnh để thêm ảnh khác.</p>

    <div v-if="slides.length > 1" class="adv-section">
      <div class="adv-head">
        <h3><Icon name="ph:timer-duotone" /> Tốc độ chuyển ảnh</h3>
        <PButton :label="showMore ? 'Thu gọn' : 'Tùy chỉnh thêm'" size="small" severity="secondary" outlined @click="showMore = !showMore">
          <template #icon><Icon :name="showMore ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
        </PButton>
      </div>
      <ul class="summary-list">
        <li>
          <Icon name="ph:play-circle-duotone" />
          <div><strong>Hiện tại:</strong> mỗi ảnh {{ seconds }} giây{{ seconds === RECOMMENDED_SECONDS ? ' (khuyên dùng)' : '' }}.</div>
        </li>
      </ul>
      <div v-if="showMore" class="adv-body">
        <AdminField label="Mỗi ảnh hiện trong" :hint="`Từ 4 đến 15 giây. Khuyên dùng ${RECOMMENDED_SECONDS} giây: đủ để khách đọc chữ mà không thấy chậm.`">
          <div class="hs__seconds">
            <PInputNumber v-model="seconds" :min="4" :max="15" suffix=" giây" show-buttons />
            <PButton v-if="seconds !== RECOMMENDED_SECONDS" label="Dùng mức khuyên dùng" severity="secondary" text size="small" @click="seconds = RECOMMENDED_SECONDS" />
          </div>
        </AdminField>
      </div>
    </div>

    <PDialog v-model:visible="picking" modal header="Chọn ảnh từ Thư viện ảnh" :style="{ width: 'min(48rem, 96vw)' }">
      <p class="muted">Bấm vào ảnh để thêm hoặc bỏ. Chỉ hiện ảnh ngang. Đã chọn {{ slides.length }}/{{ MAX }}.</p>
      <p v-if="loadingLibrary" class="muted">Đang tải…</p>
      <p v-else-if="!library.length" class="muted">Thư viện chưa có ảnh ngang nào. Tải ảnh trực tiếp ở ô bên ngoài.</p>
      <div v-else class="hs__grid">
        <button
          v-for="m in library"
          :key="m.id"
          type="button"
          class="hs__pick"
          :class="{ 'is-on': chosen(m.url) }"
          :disabled="!chosen(m.url) && slides.length >= MAX"
          :aria-pressed="chosen(m.url)"
          @click="toggle(m.url)"
        >
          <img :src="m.url" :alt="m.alt?.vi || ''" loading="lazy">
          <Icon v-if="chosen(m.url)" name="ph:check-circle-fill" class="hs__tick" />
          <span v-if="m.width < 1600" class="hs__small">Hơi nhỏ</span>
        </button>
      </div>
      <template #footer>
        <PButton label="Xong" @click="picking = false" />
      </template>
    </PDialog>
  </div>
</template>

<style scoped>
.hs { display: grid; gap: 0.9rem; }
.hs__head h3 { margin: 0 0 0.2rem; font-size: 1rem; }
.hs__tips summary {
  cursor: pointer; display: inline-flex; align-items: center; gap: 0.35rem; list-style: none;
  color: var(--accent-ink, var(--text)); font-weight: 600; font-size: 0.92rem;
}
.hs__tips summary::-webkit-details-marker { display: none; }
/* The tips start closed: a "Xem gợi ý ▾" pill makes it obvious the line opens. */
.hs__more {
  display: inline-flex; align-items: center; gap: 0.2rem; margin-left: 0.3rem; padding: 0.1rem 0.55rem;
  border: 1px solid color-mix(in srgb, var(--accent) 55%, transparent); border-radius: 999px;
  background: color-mix(in srgb, var(--accent) 10%, transparent); font-weight: 600; font-size: 0.8rem; color: var(--accent);
}
.hs__tips summary:hover .hs__more { border-color: var(--accent); background: color-mix(in srgb, var(--accent) 18%, transparent); }
.hs__caret { transition: transform 0.15s ease; }
.hs__tips[open] .hs__caret { transform: rotate(180deg); }
.hs__hide, .hs__tips[open] .hs__show { display: none; }
.hs__tips[open] .hs__hide { display: inline; }
.hs__tips ul { margin: 0.5rem 0 0; padding-left: 1.2rem; display: grid; gap: 0.3rem; font-size: 0.9rem; }
.hs__list { list-style: none; margin: 0; padding: 0; }
.hs__item { display: flex; align-items: center; gap: 0.9rem; padding: 0.7rem 0; border-bottom: 1px dashed var(--line); }
.hs__item:first-child { padding-top: 0; }
.hs__thumb { position: relative; width: 9rem; aspect-ratio: 16 / 9; border-radius: 6px; overflow: hidden; background: var(--bg-alt); flex-shrink: 0; }
.hs__thumb img { width: 100%; height: 100%; object-fit: cover; }
.hs__num { position: absolute; top: 0.3rem; left: 0.3rem; min-width: 1.3rem; height: 1.3rem; padding: 0 0.3rem; border-radius: 999px; background: rgb(12 15 13 / 0.7); color: #f1ece3; font-size: 0.75rem; display: grid; place-items: center; }
.hs__body { flex: 1; min-width: 0; display: grid; gap: 0.35rem; justify-items: start; }
.hs__label { font-weight: 600; font-size: 0.9rem; margin: 0; }
.hs__focus { min-width: 12rem; }
.hs__warn { margin: 0; font-size: 0.82rem; color: #b7791f; display: flex; gap: 0.3rem; align-items: flex-start; }
.hs__actions { display: flex; flex-direction: column; }
.hs__add { display: grid; gap: 0.5rem; justify-items: start; }
.hs__add > :first-child { justify-self: stretch; }
.hs__seconds { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.hs__grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(9rem, 1fr)); gap: 0.6rem; margin-top: 0.6rem; }
.hs__pick { position: relative; padding: 0; border: 2px solid transparent; border-radius: 6px; overflow: hidden; aspect-ratio: 16 / 10; cursor: pointer; background: var(--bg-alt); }
.hs__pick img { width: 100%; height: 100%; object-fit: cover; display: block; }
.hs__pick.is-on { border-color: var(--accent); }
.hs__pick:disabled { opacity: 0.45; cursor: not-allowed; }
.hs__tick { position: absolute; top: 0.3rem; right: 0.3rem; font-size: 1.4rem; color: var(--accent); background: #fff; border-radius: 50%; }
.hs__small { position: absolute; left: 0.3rem; bottom: 0.3rem; font-size: 0.7rem; padding: 0.05rem 0.35rem; border-radius: 4px; background: rgb(12 15 13 / 0.7); color: #f1ece3; }
@media (max-width: 560px) {
  .hs__item { flex-wrap: wrap; }
  .hs__thumb { width: 100%; }
  .hs__actions { flex-direction: row; }
}
</style>
