<script setup lang="ts">
import type { ContactChannel, ContactKind } from '~/types/site'

// Every way to reach the gym, one row each: kind · value · label · primary.
// "Chính" decides which phone / Zalo the main buttons use (one per kind).
const model = defineModel<ContactChannel[]>({ required: true })

const kinds = (Object.keys(CONTACT_KINDS) as ContactKind[]).map(k => ({ value: k, ...CONTACT_KINDS[k] }))
const placeholder: Record<ContactKind, string> = {
  Phone: '0862 088 996', Zalo: '0862 088 996', Email: 'lienhe@thefit.com.vn', WhatsApp: '+84 862 088 996', WeChat: 'ID WeChat',
  Messenger: 'https://m.me/…', Facebook: 'https://facebook.com/…', TikTok: 'https://tiktok.com/@…', Instagram: 'https://instagram.com/…', Website: 'https://…',
}
const translating = ref<number | null>(null)
const sameKind = (kind: ContactKind) => model.value.filter(c => c.kind === kind).length

function update(i: number, patch: Partial<ContactChannel>) {
  model.value = model.value.map((c, k) => (k === i ? { ...c, ...patch } : c))
}
function setPrimary(i: number) {
  const kind = model.value[i]!.kind
  model.value = model.value.map((c, k) => (c.kind === kind ? { ...c, isPrimary: k === i } : c))
}
function add(kind: ContactKind = 'Phone') {
  const first = !model.value.some(c => c.kind === kind)
  model.value = [...model.value, { kind, value: '', label: { vi: '', en: '', zh: '' }, isPrimary: first }]
}
function remove(i: number) { model.value = model.value.filter((_, k) => k !== i) }
function move(i: number, step: -1 | 1) {
  const j = i + step
  if (j < 0 || j >= model.value.length) return
  const next = [...model.value];
  [next[i], next[j]] = [next[j]!, next[i]!]
  model.value = next
}
const setLabel = (i: number, lang: 'vi' | 'en' | 'zh', v: string) =>
  update(i, { label: { vi: '', en: '', zh: '', ...(model.value[i]!.label ?? {}), [lang]: v } })
</script>

<template>
  <div class="ce">
    <div class="ce__head" aria-hidden="true">
      <span>Loại</span><span>Số / địa chỉ</span><span>Nhãn hiển thị</span><span>Chính</span><span />
    </div>

    <div v-for="(c, i) in model" :key="i" class="ce__row">
      <PSelect :model-value="c.kind" :options="kinds" option-label="label" option-value="value" aria-label="Loại" @update:model-value="update(i, { kind: $event })">
        <template #value="{ value }"><span class="ce__kind"><Icon :name="CONTACT_KINDS[value as ContactKind].icon" /> {{ CONTACT_KINDS[value as ContactKind].label }}</span></template>
        <template #option="{ option }"><span class="ce__kind"><Icon :name="option.icon" /> {{ option.label }}</span></template>
      </PSelect>
      <PInputText :model-value="c.value" :placeholder="placeholder[c.kind]" aria-label="Số hoặc địa chỉ" @update:model-value="update(i, { value: $event ?? '' })" />
      <div class="ce__label">
        <PInputText :model-value="c.label?.vi ?? ''" placeholder="VD: Hotline, HLV Cương" aria-label="Nhãn tiếng Việt" @update:model-value="setLabel(i, 'vi', $event ?? '')" />
        <button type="button" class="ce__translate" @click="translating = translating === i ? null : i">
          {{ translating === i ? 'Ẩn EN / 中文' : 'EN / 中文' }}
        </button>
        <template v-if="translating === i">
          <PInputText :model-value="c.label?.en ?? ''" placeholder="English" aria-label="Nhãn tiếng Anh" @update:model-value="setLabel(i, 'en', $event ?? '')" />
          <PInputText :model-value="c.label?.zh ?? ''" placeholder="中文" aria-label="Nhãn tiếng Trung" @update:model-value="setLabel(i, 'zh', $event ?? '')" />
        </template>
      </div>
      <div class="ce__primary">
        <button
          v-if="sameKind(c.kind) > 1"
          type="button"
          class="star"
          :class="{ 'star--on': c.isPrimary }"
          :aria-pressed="c.isPrimary"
          :title="c.isPrimary ? 'Đang là số chính cho nút Gọi / Zalo' : 'Đặt làm số chính'"
          @click="setPrimary(i)"
        >
          <Icon :name="c.isPrimary ? 'ph:star-fill' : 'ph:star'" /> {{ c.isPrimary ? 'Chính' : 'Đặt chính' }}
        </button>
        <span v-else class="ce__only" title="Chỉ có một mục loại này nên tự động là chính">Duy nhất</span>
      </div>
      <div class="row-actions">
        <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="move(i, -1)"><Icon name="ph:arrow-up" /></PButton>
        <PButton severity="secondary" text :disabled="i === model.length - 1" aria-label="Xuống" @click="move(i, 1)"><Icon name="ph:arrow-down" /></PButton>
        <PButton severity="danger" text aria-label="Xóa" @click="remove(i)"><Icon name="ph:trash" /></PButton>
      </div>
    </div>

    <div class="ce__add">
      <PButton label="Thêm số điện thoại" severity="secondary" outlined size="small" @click="add('Phone')"><template #icon><Icon name="ph:phone-plus" /></template></PButton>
      <PButton label="Thêm Zalo" severity="secondary" outlined size="small" @click="add('Zalo')"><template #icon><Icon name="ph:plus" /></template></PButton>
      <PButton label="Thêm liên kết khác" severity="secondary" outlined size="small" @click="add('Facebook')"><template #icon><Icon name="ph:plus" /></template></PButton>
    </div>
  </div>
</template>

<style scoped>
.ce { display: grid; gap: 0.5rem; }
.ce__head, .ce__row { display: grid; grid-template-columns: 11rem minmax(0, 1fr) minmax(0, 1fr) 6.5rem auto; gap: 0.5rem; align-items: start; }
.ce__head { font-size: 0.75rem; text-transform: uppercase; letter-spacing: 0.06em; color: var(--muted); padding-bottom: 0.25rem; border-bottom: 1px solid var(--line); }
.ce__head span:nth-child(4) { text-align: center; }
.ce__row { padding-block: 0.35rem; border-bottom: 1px dashed var(--line); }
.ce__primary { display: grid; justify-items: center; padding-top: 0.45rem; }
.star { display: inline-flex; align-items: center; gap: 0.25rem; font: inherit; font-size: 0.78rem; color: var(--muted); background: none; border: 1px solid var(--line); border-radius: 999px; padding: 0.15rem 0.5rem; cursor: pointer; white-space: nowrap; }
.star--on { color: #8a5a1f; border-color: #e0b878; background: #fbecd9; }
.ce__only { font-size: 0.75rem; color: var(--muted); padding-top: 0.2rem; }
.ce__kind { display: inline-flex; align-items: center; gap: 0.45rem; }
.ce__label { display: grid; gap: 0.35rem; }
.ce__translate { justify-self: start; font: inherit; font-size: 0.78rem; color: var(--muted); background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--accent); }
.ce__add { display: flex; flex-wrap: wrap; gap: 0.5rem; padding-top: 0.5rem; }
.ce__add .p-button { gap: 0.4rem; }
.row-actions { padding-top: 0.15rem; }

@media (max-width: 899px) {
  .ce__head { display: none; }
  .ce__row { grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); }
  .ce__primary { justify-items: start; }
}
</style>
