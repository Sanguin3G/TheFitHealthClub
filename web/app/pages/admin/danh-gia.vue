<script setup lang="ts">
import type { AdminReview } from '~/types/admin'
import type { ReviewSource } from '~/types/site'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const crud = useCrud<AdminReview>('reviews')
onMounted(crud.load)
const { refresh } = useAdminCounts()

// Written by visitors on the website and not yet approved: hidden + needs confirmation.
const isPending = (r: AdminReview) => r.source === 'Website' && !r.isVisible && r.needsConfirmation
const pending = computed(() => crud.items.value.filter(isPending))
const published = computed(() => crud.items.value.filter(r => !isPending(r)))
async function approve(r: AdminReview) { await crud.save({ ...r, isVisible: true, needsConfirmation: false }); refresh() }
async function reject(r: AdminReview) { if (await crud.remove(r, `đánh giá của ${r.authorName}`)) refresh() }
const shortName = (name: string) => { const p = name.trim().split(/\s+/); return p.length < 2 ? name : `${p.at(-1)} ${p[0]![0]!.toUpperCase()}.` }

const inspector = useInspector()
const selectedId = ref<number | null>(null)
watchEffect(() => {
  const items = crud.items.value
  const sel = items.find(r => r.id === selectedId.value)
  inspector.value = {
    previewPath: '/danh-gia',
    previewLabel: 'trang Đánh giá',
    stats: [
      { label: 'Đang hiện', value: items.filter(r => r.isVisible).length, total: items.length },
      { label: 'Có link bài gốc', value: items.filter(r => r.sourceUrl).length, total: items.length },
      { label: 'Đã kiểm tra', value: items.filter(r => !r.needsConfirmation).length, total: items.length },
    ],
    selected: sel
      ? {
          title: sel.authorName, subtitle: `${'★'.repeat(sel.rating)} · ${src(sel.source).label}`,
          fields: [
            { label: 'Ngày', value: sel.reviewedOn?.split('-').reverse().join('/') ?? '' },
            { label: 'Ngôn ngữ', value: languages.find(l => l.value === sel.language)?.label ?? sel.language },
            { label: 'Link gốc', value: sel.sourceUrl ? 'Có' : 'Chưa có' },
          ],
          isVisible: sel.isVisible, needsConfirmation: sel.needsConfirmation,
          onToggleVisible: () => crud.save({ ...sel, isVisible: !sel.isVisible }),
          onToggleConfirm: () => crud.save({ ...sel, needsConfirmation: !sel.needsConfirmation }),
          onEdit: () => open(sel),
        }
      : null,
    tips: ['Chép nguyên văn lời khách và dán link bài gốc để khách khác tự kiểm chứng.', 'Điểm và số lượt đánh giá Google nhập ở Thông tin chung, kèm ngày cập nhật.', 'Đánh giá của chủ / nhân viên luôn bị ẩn.'],
  }
})

const sources: { value: ReviewSource, label: string, icon: string }[] = [
  { value: 'Google', label: 'Google', icon: 'simple-icons:google' },
  { value: 'Facebook', label: 'Facebook', icon: 'simple-icons:facebook' },
  { value: 'Zalo', label: 'Zalo', icon: 'simple-icons:zalo' },
  { value: 'Website', label: 'Trang web', icon: 'ph:globe-duotone' },
  { value: 'InPerson', label: 'Tại phòng tập', icon: 'ph:handshake-duotone' },
]
const languages = [{ value: 'vi', label: 'Tiếng Việt' }, { value: 'en', label: 'English' }, { value: 'zh', label: '中文' }]
const src = (s: ReviewSource) => sources.find(x => x.value === s)!

const editing = ref<AdminReview | null>(null)
const closeEditing = useDraft(editing)
const open = (r?: AdminReview) => {
  editing.value = r
    ? (isPending(r) ? JSON.parse(JSON.stringify(r)) : crud.draft(r))
    : { id: 0, authorName: '', source: 'Google', externalId: null, rating: 5, text: '', language: 'vi', sourceUrl: null, reviewedOn: null, sortOrder: crud.items.value.length + 1, isVisible: true, needsConfirmation: false, photoUrls: [], contactEmail: null, contactPhone: null, shortName: false }
}
async function save() {
  if (!editing.value) return
  await crud.save({ ...editing.value, reviewedOn: editing.value.reviewedOn || null, sourceUrl: editing.value.sourceUrl || null })
  editing.value = null
}
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Đánh giá</h1>
        <p class="muted">
          Chép đánh giá của khách từ Google, Facebook, Zalo vào đây (kèm link gốc nếu có).
          Đánh giá của chủ / nhân viên được ẩn tự động theo danh sách tên ở <NuxtLink to="/admin/thong-tin">Thông tin chung</NuxtLink>.
        </p>
      </div>
      <div class="page__actions">
        <a href="/api/admin/exports/reviews?format=xlsx" class="dl-btn"><Icon name="ph:file-xls-duotone" /> Xuất Excel</a>
        <a href="/api/admin/exports/reviews?format=csv" class="dl-btn"><Icon name="ph:file-csv-duotone" /> CSV</a>
        <PButton label="Thêm đánh giá" @click="open()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
    </header>

    <section v-if="pending.length" class="panel panel--pending">
      <h2><Icon name="ph:hourglass-medium-duotone" /> Chờ duyệt <span class="chip chip--warn">{{ pending.length }}</span></h2>
      <p class="muted">Khách vừa viết trên trang web. Đọc rồi bấm Duyệt để hiện lên trang, hoặc Xóa nếu là tin rác.</p>
      <article v-for="r in pending" :key="r.id" class="pend">
        <p><strong>{{ r.authorName }}</strong> <span class="stars">{{ '★'.repeat(r.rating) }}</span>
          <span v-if="r.shortName" class="chip">Hiện là "{{ shortName(r.authorName) }}"</span>
          <span class="muted"> · {{ r.reviewedOn?.split('-').reverse().join('/') }}</span></p>
        <p class="pend__text">"{{ r.text }}"</p>
        <div v-if="r.photoUrls.length" class="photos"><a v-for="u in r.photoUrls" :key="u" :href="u" target="_blank"><img :src="u" alt=""></a></div>
        <p v-if="r.contactEmail || r.contactPhone" class="pend__contact">
          <Icon name="ph:lock-simple-duotone" /> Liên hệ riêng:
          <MaskedValue :value="r.contactEmail" /> <MaskedValue :value="r.contactPhone" />
        </p>
        <div class="page__actions">
          <PButton label="Duyệt, hiện lên trang" size="small" @click="approve(r)"><template #icon><Icon name="ph:check" /></template></PButton>
          <PButton label="Sửa" severity="secondary" text size="small" @click="open(r)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
          <PButton label="Xóa" severity="danger" text size="small" @click="reject(r)"><template #icon><Icon name="ph:trash" /></template></PButton>
        </div>
      </article>
    </section>

    <section class="panel">
      <AdminEmpty v-if="!published.length && !crud.loading.value" icon="ph:star-duotone" title="Chưa có đánh giá nào đang hiện" text="Đánh giá khách gửi từ trang web sẽ chờ bạn duyệt ở trên, rồi mới hiện ra đây." />
      <table class="list">
        <tbody>
          <tr v-for="(r, i) in published" :key="r.id" class="is-selectable" :class="{ 'is-selected': selectedId === r.id }" @click="selectedId = r.id">
            <td>
              <Icon :name="src(r.source).icon" />
              <span>
                <strong>{{ r.authorName }}</strong> <span class="stars">{{ '★'.repeat(r.rating) }}</span><br>
                <span class="muted quote">"{{ r.text }}"</span>
                <span v-if="r.photoUrls.length" class="chip"><Icon name="ph:image" /> {{ r.photoUrls.length }}</span>
                <span v-if="!r.isVisible" class="chip chip--off">Đang ẩn</span>
                <ConfirmChip v-if="r.needsConfirmation" @confirm="crud.confirm(r)" />
              </span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="crud.move(published, r, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === published.length - 1" aria-label="Xuống" @click="crud.move(published, r, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="open(r)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xóa" @click="crud.remove(r, r.authorName)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <PDialog :visible="!!editing" modal :header="editing?.id ? 'Sửa đánh giá' : 'Thêm đánh giá'" :style="{ width: 'min(40rem, 96vw)' }" @update:visible="closeEditing">
      <form v-if="editing" class="form-grid" @submit.prevent="save">
        <div class="form-grid form-grid--2">
          <AdminField label="Tên khách" required><PInputText v-model="editing.authorName" fluid required /></AdminField>
          <AdminField label="Nguồn">
            <PSelect v-model="editing.source" :options="sources" option-label="label" option-value="value" fluid>
              <template #option="{ option }"><span class="src-opt"><Icon :name="option.icon" /> {{ option.label }}</span></template>
            </PSelect>
          </AdminField>
          <AdminField label="Số sao"><PRating v-model="editing.rating" :cancel="false" /></AdminField>
          <AdminField label="Ngày đánh giá"><PInputText v-model="editing.reviewedOn" type="date" fluid /></AdminField>
        </div>
        <AdminField label="Nội dung" required hint="Giữ nguyên lời khách viết."><PTextarea v-model="editing.text" rows="4" auto-resize fluid required /></AdminField>
        <div class="form-grid form-grid--2">
          <AdminField label="Ngôn ngữ của đánh giá"><PSelect v-model="editing.language" :options="languages" option-label="label" option-value="value" fluid /></AdminField>
          <AdminField label="Link bài gốc" hint="Khách bấm vào để xem đánh giá gốc."><PInputText v-model="editing.sourceUrl" fluid /></AdminField>
        </div>
        <AdminField label="Ảnh kèm đánh giá (tối đa 3)">
          <div class="photos">
            <span v-for="(u, k) in editing.photoUrls" :key="u" class="photos__item">
              <img :src="u" alt="">
              <button type="button" aria-label="Bỏ ảnh" @click="editing.photoUrls.splice(k, 1)"><Icon name="ph:x-bold" /></button>
            </span>
          </div>
          <DropZone v-if="editing.photoUrls.length < 3" compact multiple label="Kéo ảnh vào đây hoặc bấm để thêm" @uploaded="img => editing && editing.photoUrls.length < 3 && editing.photoUrls.push(img.url)" />
        </AdminField>
        <div v-if="editing.contactEmail || editing.contactPhone" class="pend__contact">
          <Icon name="ph:lock-simple-duotone" /> Liên hệ riêng của khách (không hiện trên trang):
          <MaskedValue :value="editing.contactEmail" /> <MaskedValue :value="editing.contactPhone" />
        </div>
        <div class="flag-row">
          <label><PCheckbox v-model="editing.shortName" binary /> Chỉ hiện tên viết tắt<template v-if="editing.shortName && editing.authorName"> ({{ shortName(editing.authorName) }})</template></label>
          <label><PToggleSwitch v-model="editing.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="editing.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
        </div>
        <div class="page__actions">
          <PButton type="submit" label="Lưu" />
          <PButton label="Huỷ" severity="secondary" outlined @click="closeEditing" />
        </div>
      </form>
    </PDialog>
  </div>
</template>

<style scoped>
.stars { color: var(--accent); letter-spacing: 0.1em; font-size: 0.85rem; }
.quote { display: inline-block; max-width: 60ch; font-size: 0.9rem; }
.src-opt { display: inline-flex; align-items: center; gap: 0.5rem; }
.panel--pending { border-color: color-mix(in srgb, var(--accent) 50%, var(--line)); }
.pend { display: grid; gap: 0.4rem; padding: 0.85rem 0; border-top: 1px solid var(--line); }
.pend__text { max-width: 70ch; }
.pend__contact { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; font-size: 0.88rem; color: var(--muted); }
.photos { display: flex; flex-wrap: wrap; gap: 0.5rem; }
.photos img { width: 5rem; height: 5rem; object-fit: cover; border-radius: 6px; border: 1px solid var(--line); display: block; }
.photos__item { position: relative; }
.photos__item button { position: absolute; top: 0.2rem; right: 0.2rem; width: 1.3rem; height: 1.3rem; border-radius: 50%; border: 0; display: grid; place-items: center; font-size: 0.65rem; color: #fff; background: rgb(0 0 0 / 0.6); cursor: pointer; }
.dl-btn { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.85rem; padding: 0.4rem 0.7rem; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); color: var(--text); text-decoration: none; }
.dl-btn:hover { border-color: var(--accent); }
</style>
