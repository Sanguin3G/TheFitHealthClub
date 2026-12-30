<script setup lang="ts">
// Right-hand panel, like an IDE's inspector: this page's public preview, status bars,
// the clicked item's details, and tips. Sections fold open/closed and remember it.
// Folded away it leaves a slim strip with one icon per section; an icon opens the panel at that section.
const shown = defineModel<boolean>({ required: true })
const inspector = useInspector()
const api = useAdminApi()
const open = useLocalStorage<Record<string, boolean>>('thefit-admin-inspector-sections', { preview: true, status: true, selected: true, tips: true })
const toggle = (k: string) => { open.value = { ...open.value, [k]: !open.value[k] } }

// The note is what a folded section still tells you.
const sections = computed(() => {
  const { previewPath, stats, selected, tips } = inspector.value
  const total = stats.reduce((n, s) => n + s.total, 0)
  return [
    ...(previewPath ? [{ key: 'preview', label: 'Trang này trên web', icon: 'ph:browser-duotone', note: '', mark: false }] : []),
    ...(stats.length ? [{ key: 'status', label: 'Tình trạng', icon: 'ph:chart-bar-horizontal-duotone', note: total ? `${pct(stats.reduce((n, s) => n + s.value, 0), total)}%` : '', mark: false }] : []),
    { key: 'selected', label: 'Mục đang chọn', icon: 'ph:cursor-click-duotone', note: selected?.title ?? '', mark: !!selected },
    ...(tips.length ? [{ key: 'tips', label: 'Mẹo', icon: 'ph:lightbulb-duotone', note: `${tips.length}`, mark: false }] : []),
  ]
})
const root = ref<HTMLElement>()
async function openAt(key: string) {
  open.value = { ...open.value, [key]: true }
  shown.value = true
  await nextTick()
  const title = root.value?.querySelector<HTMLElement>(`[data-section="${key}"]`)
  title?.focus({ preventScroll: true })
  title?.scrollIntoView({ block: 'nearest', behavior: 'smooth' })
}

// Reload the preview after every successful save so the owner sees the change.
const previewKey = computed(() => `${inspector.value.previewPath}-${api.saveCount.value}`)
const pct = (v: number, t: number) => (t ? Math.round((v / t) * 100) : 0)
</script>

<template>
  <aside ref="root" class="insp" :class="{ 'is-strip': !shown }" aria-label="Bảng thông tin">
    <!-- One button for both states, so the keyboard focus stays put. -->
    <header class="insp__head">
      <span v-if="shown">Bảng thông tin</span>
      <button type="button" class="insp__icon" :title="shown ? 'Thu gọn' : 'Mở bảng thông tin'" :aria-label="shown ? 'Thu gọn bảng thông tin' : 'Mở bảng thông tin'" :aria-expanded="shown" @click="shown = !shown">
        <Icon :name="shown ? 'ph:caret-double-right' : 'ph:caret-double-left'" />
      </button>
    </header>

    <nav v-if="!shown" class="insp__strip" aria-label="Các mục trong bảng thông tin">
      <button v-for="x in sections" :key="x.key" type="button" class="insp__icon" :title="x.note ? `${x.label}: ${x.note}` : x.label" :aria-label="x.label" @click="openAt(x.key)">
        <Icon :name="x.icon" /><i v-if="x.mark" class="insp__mark" />
      </button>
    </nav>

    <div v-else class="insp__panel">
      <section v-for="x in sections" :key="x.key" class="insp__sec" :class="{ 'is-open': open[x.key] }">
        <button type="button" class="insp__title" :data-section="x.key" :aria-expanded="!!open[x.key]" @click="toggle(x.key)">
          <Icon :name="x.icon" class="insp__title-icon" /> <span>{{ x.label }}</span>
          <span v-if="!open[x.key] && x.note" class="insp__note">{{ x.note }}</span>
          <Icon name="ph:caret-down" class="insp__caret" />
        </button>
        <div class="insp__fold" :inert="!open[x.key]">
          <div v-if="x.key === 'preview'" class="insp__body">
            <div class="preview">
              <iframe v-if="open.preview" :key="previewKey" :src="inspector.previewPath" title="Xem trước trang web" loading="lazy" tabindex="-1" />
            </div>
            <a :href="inspector.previewPath" target="_blank" class="insp__link"><Icon name="ph:arrow-square-out" /> Mở {{ inspector.previewLabel ?? inspector.previewPath }}</a>
          </div>
          <div v-else-if="x.key === 'status'" class="insp__body stats">
            <component
              :is="s.onClick ? 'button' : 'div'"
              v-for="s in inspector.stats"
              :key="s.label"
              :type="s.onClick ? 'button' : undefined"
              class="stat"
              :class="{ 'stat--link': s.onClick }"
              @click="s.onClick?.()"
            >
              <span class="stat__row"><span>{{ s.label }}</span><span class="stat__num">{{ s.value }}/{{ s.total }}</span></span>
              <span class="bar"><span class="bar__fill" :class="{ 'bar__fill--done': s.value === s.total }" :style="{ width: `${pct(s.value, s.total)}%` }" /></span>
            </component>
          </div>
          <div v-else-if="x.key === 'selected'" class="insp__body">
            <p v-if="!inspector.selected" class="muted insp__empty"><Icon name="ph:cursor-click-duotone" /> Bấm vào một dòng để xem chi tiết ở đây.</p>
            <template v-else>
              <img v-if="inspector.selected.image" :src="inspector.selected.image" alt="" class="sel__img">
              <p class="sel__title">{{ inspector.selected.title }}</p>
              <p v-if="inspector.selected.subtitle" class="muted sel__sub">{{ inspector.selected.subtitle }}</p>
              <dl class="sel__fields">
                <template v-for="f in inspector.selected.fields" :key="f.label">
                  <dt>{{ f.label }}</dt><dd>{{ f.value || '—' }}</dd>
                </template>
              </dl>
              <div class="sel__toggles">
                <label v-if="inspector.selected.onToggleVisible"><PToggleSwitch :model-value="inspector.selected.isVisible" @update:model-value="inspector.selected.onToggleVisible()" /> Hiện trên trang</label>
                <label v-if="inspector.selected.onToggleConfirm"><PCheckbox :model-value="!inspector.selected.needsConfirmation" binary @update:model-value="inspector.selected.onToggleConfirm()" /> Đã kiểm tra, đúng rồi</label>
              </div>
              <PButton v-if="inspector.selected.onEdit" label="Sửa chi tiết" size="small" severity="secondary" outlined @click="inspector.selected.onEdit()">
                <template #icon><Icon name="ph:pencil-simple" /></template>
              </PButton>
            </template>
          </div>
          <ul v-else class="insp__body tips">
            <li v-for="tip in inspector.tips" :key="tip"><Icon name="ph:lightbulb-duotone" /> {{ tip }}</li>
          </ul>
        </div>
      </section>
    </div>
  </aside>
</template>

<style scoped>
.insp { height: 100%; overflow: hidden auto; scrollbar-width: thin; display: grid; grid-template-columns: minmax(0, 1fr); align-content: start; background: var(--surface); border-left: 1px solid var(--line); font-size: 0.88rem; }
.insp__head { position: sticky; top: 0; z-index: 1; display: flex; align-items: center; justify-content: space-between; padding: 0.75rem 1rem; background: var(--surface); border-bottom: 1px solid var(--line); font-weight: 600; }
.insp__icon { display: grid; place-items: center; font-size: 1.1rem; color: var(--muted); background: none; border: 0; padding: 0.2rem; border-radius: 4px; cursor: pointer; }
.insp__icon:hover { background: var(--bg-alt); color: var(--text); }
.insp.is-strip .insp__head { justify-content: center; padding-inline: 0; }
.insp__strip { display: grid; justify-items: center; gap: 0.35rem; padding: 0.6rem 0; }
.insp__strip .insp__icon { position: relative; font-size: 1.2rem; width: 2.25rem; height: 2.25rem; padding: 0; }
.insp__mark { position: absolute; top: 0.3rem; right: 0.3rem; width: 0.45rem; height: 0.45rem; border-radius: 50%; background: var(--season, var(--accent)); }
.insp__icon:focus-visible, .insp__title:focus-visible { outline: 2px solid var(--accent); outline-offset: -2px; }
/* As wide as the open panel from the start, so the text doesn't rewrap while it slides out. */
.insp__panel { min-width: min(var(--insp) - 1rem, 90vw - 1rem); }
.insp__sec { border-bottom: 1px solid var(--line); }
.insp__title { display: flex; align-items: center; gap: 0.5rem; width: 100%; padding: 0.65rem 1rem; font: inherit; font-weight: 600; color: var(--text); background: none; border: 0; cursor: pointer; text-align: left; }
.insp__title:hover { background: var(--bg-alt); }
.insp__title-icon { flex-shrink: 0; color: var(--accent); }
.insp__title > span:first-of-type { white-space: nowrap; }
.insp__note { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; margin-left: auto; font-weight: 400; font-size: 0.8rem; color: var(--muted); }
.insp__caret { flex-shrink: 0; margin-left: auto; font-size: 0.8rem; color: var(--muted); transform: rotate(-90deg); transition: transform 0.2s ease; }
.insp__note + .insp__caret { margin-left: 0; }
.is-open > .insp__title .insp__caret { transform: none; }
.insp__fold { display: grid; grid-template-rows: 0fr; transition: grid-template-rows 0.22s ease; }
.is-open > .insp__fold { grid-template-rows: 1fr; }
.insp__fold > * { min-height: 0; overflow: hidden; }
.insp__sec:not(.is-open) .insp__body { padding-bottom: 0; }
@media (prefers-reduced-motion: reduce) { .insp__fold, .insp__caret { transition: none; } }
.insp__body { padding: 0 1rem 0.9rem; display: grid; gap: 0.6rem; }
.insp__link { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.82rem; }
.insp__empty { display: flex; gap: 0.4rem; align-items: center; }

.preview { position: relative; width: 100%; aspect-ratio: 4 / 3; overflow: hidden; border: 1px solid var(--line); border-radius: 6px; background: var(--bg-alt); }
.preview iframe { position: absolute; top: 0; left: 0; width: 250%; height: 250%; border: 0; transform: scale(0.4); transform-origin: 0 0; pointer-events: none; }

.stat { display: grid; gap: 0.3rem; font: inherit; color: var(--text); background: none; border: 0; padding: 0; text-align: left; }
.stat--link { cursor: pointer; }
.stat--link:hover .stat__row span:first-child { text-decoration: underline; text-decoration-color: var(--accent); }
.stat__row { display: flex; justify-content: space-between; gap: 0.5rem; }
.stat__num { color: var(--muted); font-variant-numeric: tabular-nums; }
.bar { height: 5px; border-radius: 999px; background: var(--bg-alt); overflow: hidden; }
.bar__fill { display: block; height: 100%; background: #d39a4b; border-radius: inherit; transition: width 0.3s ease; }
.bar__fill--done { background: #3a7a5f; }

.sel__img { width: 100%; aspect-ratio: 4 / 3; object-fit: cover; border-radius: 6px; border: 1px solid var(--line); }
.sel__title { font-weight: 600; font-size: 0.95rem; }
.sel__sub { margin-top: -0.4rem; }
.sel__fields { display: grid; grid-template-columns: auto 1fr; gap: 0.3rem 0.75rem; margin: 0; }
.sel__fields dt { color: var(--muted); }
.sel__fields dd { margin: 0; text-align: right; }
.sel__toggles { display: grid; gap: 0.5rem; }
.sel__toggles label { display: flex; align-items: center; gap: 0.5rem; }

.tips { list-style: none; margin: 0; }
.tips li { display: flex; gap: 0.45rem; align-items: flex-start; color: var(--muted); line-height: 1.45; }
.tips li :first-child { flex-shrink: 0; margin-top: 0.15rem; color: var(--accent); }
</style>
