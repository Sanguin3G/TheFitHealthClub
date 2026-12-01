<script setup lang="ts">
// Right-hand panel, like an IDE's inspector: this page's public preview, status bars,
// the clicked item's details, and tips. Sections fold open/closed and remember it.
const emit = defineEmits<{ close: [] }>()
const inspector = useInspector()
const api = useAdminApi()
const open = useLocalStorage<Record<string, boolean>>('thefit-admin-inspector-sections', { preview: true, status: true, selected: true, tips: true })
const toggle = (k: string) => { open.value = { ...open.value, [k]: !open.value[k] } }

// Reload the preview after every successful save so the owner sees the change.
const previewKey = computed(() => `${inspector.value.previewPath}-${api.saveCount.value}`)
const pct = (v: number, t: number) => (t ? Math.round((v / t) * 100) : 0)
</script>

<template>
  <aside class="insp" aria-label="Bảng thông tin">
    <header class="insp__head">
      <span>Bảng thông tin</span>
      <button type="button" class="insp__icon" title="Ẩn bảng thông tin" aria-label="Ẩn bảng thông tin" @click="emit('close')">
        <Icon name="ph:sidebar-simple" class="flip" />
      </button>
    </header>

    <section v-if="inspector.previewPath" class="insp__sec">
      <button type="button" class="insp__title" :aria-expanded="open.preview" @click="toggle('preview')">
        <Icon :name="open.preview ? 'ph:caret-down' : 'ph:caret-right'" /> Trang này trên web
      </button>
      <div v-if="open.preview" class="insp__body">
        <div class="preview">
          <iframe :key="previewKey" :src="inspector.previewPath" title="Xem trước trang web" loading="lazy" tabindex="-1" />
        </div>
        <a :href="inspector.previewPath" target="_blank" class="insp__link"><Icon name="ph:arrow-square-out" /> Mở {{ inspector.previewLabel ?? inspector.previewPath }}</a>
      </div>
    </section>

    <section v-if="inspector.stats.length" class="insp__sec">
      <button type="button" class="insp__title" :aria-expanded="open.status" @click="toggle('status')">
        <Icon :name="open.status ? 'ph:caret-down' : 'ph:caret-right'" /> Tình trạng
      </button>
      <div v-if="open.status" class="insp__body stats">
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
    </section>

    <section class="insp__sec">
      <button type="button" class="insp__title" :aria-expanded="open.selected" @click="toggle('selected')">
        <Icon :name="open.selected ? 'ph:caret-down' : 'ph:caret-right'" /> Mục đang chọn
      </button>
      <div v-if="open.selected" class="insp__body">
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
    </section>

    <section v-if="inspector.tips.length" class="insp__sec">
      <button type="button" class="insp__title" :aria-expanded="open.tips" @click="toggle('tips')">
        <Icon :name="open.tips ? 'ph:caret-down' : 'ph:caret-right'" /> Mẹo
      </button>
      <ul v-if="open.tips" class="insp__body tips">
        <li v-for="tip in inspector.tips" :key="tip"><Icon name="ph:lightbulb-duotone" /> {{ tip }}</li>
      </ul>
    </section>
  </aside>
</template>

<style scoped>
.insp { height: 100%; overflow-y: auto; display: grid; align-content: start; background: var(--surface); border-left: 1px solid var(--line); font-size: 0.88rem; }
.insp__head { position: sticky; top: 0; z-index: 1; display: flex; align-items: center; justify-content: space-between; padding: 0.75rem 1rem; background: var(--surface); border-bottom: 1px solid var(--line); font-weight: 600; }
.insp__icon { display: grid; place-items: center; font-size: 1.1rem; color: var(--muted); background: none; border: 0; padding: 0.2rem; border-radius: 4px; cursor: pointer; }
.insp__icon:hover { background: var(--bg-alt); color: var(--text); }
.flip { transform: scaleX(-1); }
.insp__sec { border-bottom: 1px solid var(--line); }
.insp__title { display: flex; align-items: center; gap: 0.4rem; width: 100%; padding: 0.65rem 1rem; font: inherit; font-weight: 600; color: var(--text); background: none; border: 0; cursor: pointer; text-align: left; }
.insp__title:hover { background: var(--bg-alt); }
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
