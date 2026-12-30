<script setup lang="ts">
import type { AdminSocialPost } from '~/types/admin'
import { emptyText } from '~/types/admin'
import type { SocialCategory, SocialPlatform } from '~/types/site'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const crud = useCrud<AdminSocialPost>('social-posts')
onMounted(crud.load)

const platforms: { value: SocialPlatform, label: string, icon: string }[] = [
  { value: 'Facebook', label: 'Facebook', icon: 'simple-icons:facebook' },
  { value: 'TikTok', label: 'TikTok', icon: 'simple-icons:tiktok' },
  { value: 'Instagram', label: 'Instagram', icon: 'simple-icons:instagram' },
  { value: 'YouTube', label: 'YouTube', icon: 'simple-icons:youtube' },
  { value: 'Other', label: 'Khác', icon: 'ph:link-duotone' },
]

const categories: { value: SocialCategory, label: string }[] = [
  { value: 'Info', label: 'Kiến thức & mẹo tập' },
  { value: 'Transformation', label: 'Trước & sau' },
  { value: 'ShortVideo', label: 'Video ngắn' },
  { value: 'Studio', label: 'Tin phòng tập' },
]

const catLabel = (c: SocialCategory) => categories.find(x => x.value === c)?.label ?? c
const platMeta = (p: SocialPlatform) => platforms.find(x => x.value === p) ?? platforms[4]!

const filter = ref<'all' | 'events' | SocialCategory>('all')
const shown = computed(() => crud.items.value.filter((p) => {
  if (filter.value === 'all') return true
  if (filter.value === 'events') return p.isEvent
  return p.category === filter.value
}))

const selectedId = ref<number | null>(null)
const inspector = useInspector()
watchEffect(() => {
  const items = crud.items.value
  const sel = items.find(x => x.id === selectedId.value)
  inspector.value = {
    previewPath: '/tin-tuc',
    previewLabel: 'trang Tin tức',
    stats: [
      { label: 'Đang hiện', value: items.filter(x => x.isVisible).length, total: items.length },
      { label: 'Đã kiểm tra', value: items.filter(x => !x.needsConfirmation).length, total: items.length },
      { label: 'Đánh dấu sự kiện', value: items.filter(x => x.isEvent).length, total: items.length },
    ],
    selected: sel
      ? {
          title: sel.title.vi,
          subtitle: `${platMeta(sel.platform).label} · ${catLabel(sel.category)}`,
          fields: [
            { label: 'Ngày đăng', value: sel.publishedOn?.split('-').reverse().join('/') ?? '—' },
            { label: 'Ghim', value: sel.isPinned ? 'Có' : 'Không' },
            { label: 'Sự kiện', value: sel.isEvent ? (sel.eventDate?.split('-').reverse().join('/') ?? 'Có') : 'Không' },
          ],
          isVisible: sel.isVisible,
          needsConfirmation: sel.needsConfirmation,
          onToggleVisible: () => crud.save({ ...sel, isVisible: !sel.isVisible }),
          onToggleConfirm: () => crud.save({ ...sel, needsConfirmation: !sel.needsConfirmation }),
          onEdit: () => open(sel),
        }
      : null,
    tips: [
      'Dán link bài Facebook, TikTok, Instagram hoặc YouTube; hệ thống tự nhận nền tảng.',
      'Trang web chỉ hiển thị tóm tắt nhẹ, chỉ tải trình phát khi khách bấm "Xem tại đây".',
      'Cần báo sự kiện (khai giảng, workshop)? Bật "Đánh dấu là sự kiện" ngay trong bài đăng đó.',
    ],
  }
})

const editing = ref<AdminSocialPost | null>(null)
const closeEditing = useDraft(editing)
function open(p?: AdminSocialPost) {
  editing.value = p
    ? crud.draft(p)
    : {
        id: 0,
        platform: 'Facebook',
        category: 'Info',
        title: emptyText(),
        summary: emptyText(),
        url: '',
        thumbnailUrl: null,
        publishedOn: vnToday(),
        isPinned: false,
        isEvent: false,
        eventDate: null,
        eventEndDate: null,
        sortOrder: crud.items.value.length + 1,
        isVisible: true,
        needsConfirmation: false,
      }
  if (editing.value && !editing.value.summary) editing.value.summary = emptyText()
}

function detectFromUrl(raw: string) {
  if (!editing.value || editing.value.id !== 0) return
  const u = raw.toLowerCase()
  if (u.includes('tiktok.com')) {
    editing.value.platform = 'TikTok'
    editing.value.category = 'ShortVideo'
  }
  else if (u.includes('instagram.com')) {
    editing.value.platform = 'Instagram'
    if (u.includes('/reel/')) editing.value.category = 'ShortVideo'
  }
  else if (u.includes('youtube.com') || u.includes('youtu.be')) {
    editing.value.platform = 'YouTube'
    if (u.includes('/shorts/')) editing.value.category = 'ShortVideo'
  }
  else if (u.includes('facebook.com') || u.includes('fb.watch')) {
    editing.value.platform = 'Facebook'
    if (u.includes('/reel/')) editing.value.category = 'ShortVideo'
  }
}

async function save() {
  if (!editing.value) return
  const e = editing.value
  await crud.save({
    ...e,
    summary: e.summary?.vi?.trim() ? e.summary : null,
    publishedOn: e.publishedOn || null,
    eventDate: e.isEvent ? (e.eventDate || null) : null,
    eventEndDate: e.isEvent ? (e.eventEndDate || null) : null,
  })
  editing.value = null
}
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Bài đăng & mạng xã hội</h1>
        <p class="muted">Gắn link bài Facebook, TikTok, video ngắn hoặc kết quả học viên để khách xem gọn tại trang Tin tức.</p>
      </div>
      <div class="page__actions">
        <PButton label="Thêm bài đăng" @click="open()"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
    </header>

    <div class="tabbar" role="tablist">
      <button type="button" role="tab" :aria-selected="filter === 'all'" @click="filter = 'all'">Tất cả <span class="chip">{{ crud.items.value.length }}</span></button>
      <button v-for="c in categories" :key="c.value" type="button" role="tab" :aria-selected="filter === c.value" @click="filter = c.value">{{ c.label }}</button>
      <button type="button" role="tab" :aria-selected="filter === 'events'" @click="filter = 'events'"><Icon name="ph:calendar-star-duotone" /> Sự kiện</button>
    </div>

    <section class="panel">
      <AdminEmpty v-if="!shown.length && !crud.loading.value" icon="ph:share-network-duotone" title="Chưa có bài đăng nào trong mục này" text="Dán link bài Facebook, TikTok, Instagram hoặc YouTube để thêm." />
      <table v-else class="list">
        <tbody>
          <tr v-for="(p, i) in shown" :key="p.id" class="is-selectable" :class="{ 'is-selected': selectedId === p.id }" @click="selectedId = p.id">
            <td>
              <img v-if="p.thumbnailUrl" :src="p.thumbnailUrl" alt="" class="thumb">
              <Icon v-else :name="platMeta(p.platform).icon" />
              <span>
                <strong>{{ p.title.vi }}</strong>
                <span class="chip">{{ catLabel(p.category) }}</span>
                <span v-if="p.isPinned" class="chip chip--warn"><Icon name="ph:push-pin-duotone" /> Ghim</span>
                <span v-if="p.isEvent" class="chip chip--warn"><Icon name="ph:calendar-star-duotone" /> {{ p.eventDate ? p.eventDate.split('-').reverse().join('/') : 'Sự kiện' }}</span>
                <span v-if="!p.isVisible" class="chip chip--off">Đang ẩn</span>
                <ConfirmChip v-if="p.needsConfirmation" @confirm="crud.confirm(p)" />
                <br v-if="p.summary?.vi">
                <span v-if="p.summary?.vi" class="muted sub">{{ p.summary.vi }}</span>
              </span>
            </td>
            <td class="num">
              <div class="row-actions">
                <PButton severity="secondary" text :disabled="i === 0" aria-label="Lên" @click="crud.move(shown, p, -1)"><Icon name="ph:arrow-up" /></PButton>
                <PButton severity="secondary" text :disabled="i === shown.length - 1" aria-label="Xuống" @click="crud.move(shown, p, 1)"><Icon name="ph:arrow-down" /></PButton>
                <PButton label="Sửa" severity="secondary" text @click="open(p)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
                <PButton severity="danger" text aria-label="Xóa" @click="crud.remove(p, p.title.vi)"><Icon name="ph:trash" /></PButton>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <PDialog :visible="!!editing" modal :header="editing?.id ? 'Sửa bài đăng' : 'Thêm bài đăng mạng xã hội'" :style="{ width: 'min(44rem, 96vw)' }" @update:visible="closeEditing">
      <form v-if="editing" class="form-grid" @submit.prevent="save">
        <AdminField label="Link bài viết / video" required hint="Dán link Facebook, TikTok, Instagram hoặc YouTube.">
          <PInputText v-model="editing!.url" placeholder="https://www.facebook.com/..." fluid required @update:model-value="detectFromUrl($event ?? '')" />
        </AdminField>

        <div class="form-grid form-grid--2">
          <AdminField label="Nền tảng">
            <PSelect v-model="editing!.platform" :options="platforms" option-label="label" option-value="value" fluid />
          </AdminField>
          <AdminField label="Phân loại">
            <PSelect v-model="editing!.category" :options="categories" option-label="label" option-value="value" fluid />
          </AdminField>
        </div>

        <LocalizedField v-model="editing!.title" label="Tiêu đề ngắn" required hint="Viết ngắn gọn để khách lướt qua là hiểu nội dung." />
        <LocalizedField v-model="editing!.summary!" label="Tóm tắt (1–2 dòng)" multiline :rows="2" />

        <div class="form-grid form-grid--2">
          <ImagePicker v-model="editing!.thumbnailUrl" label="Ảnh đại diện" hint="Dùng ảnh thật của chính bài đăng đó (tải ảnh từ bài về rồi kéo vào đây)." />
          <p v-if="editing!.category === 'Transformation'" class="consent">
            <Icon name="ph:hand-heart-duotone" /> Ảnh trước & sau là ảnh cá nhân của khách: chỉ đăng khi khách đã đồng ý. Nếu chưa chắc, chọn một ảnh khác trong bài (ảnh máy, ảnh chữ, ảnh phòng tập).
          </p>
          <AdminField label="Ngày đăng">
            <PInputText v-model="editing!.publishedOn" type="date" fluid />
          </AdminField>
        </div>

        <div class="flag-row">
          <label><PToggleSwitch v-model="editing!.isEvent" /> Đánh dấu là sự kiện</label>
          <label><PToggleSwitch v-model="editing!.isPinned" /> Ghim lên đầu</label>
        </div>

        <div v-if="editing!.isEvent" class="form-grid form-grid--2">
          <AdminField label="Ngày diễn ra sự kiện"><PInputText v-model="editing!.eventDate" type="date" fluid /></AdminField>
          <AdminField label="Đến hết ngày (nếu kéo dài)"><PInputText v-model="editing!.eventEndDate" type="date" fluid /></AdminField>
        </div>

        <div class="flag-row">
          <label><PToggleSwitch v-model="editing!.isVisible" /> Hiện trên trang</label>
          <label><PCheckbox v-model="editing!.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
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
.sub { font-size: 0.85rem; }
.consent { display: flex; gap: 0.5rem; align-items: flex-start; font-size: 0.88rem; padding: 0.6rem 0.75rem; border-radius: 6px; background: color-mix(in srgb, #b7791f 10%, var(--surface)); border: 1px solid color-mix(in srgb, #b7791f 35%, var(--line)); }
.consent .iconify { color: #b7791f; font-size: 1.2rem; flex-shrink: 0; }
</style>
