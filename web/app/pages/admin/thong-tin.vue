<script setup lang="ts">
import type { AdminSettings } from '~/types/admin'
import { emptyText } from '~/types/admin'
import type { Day } from '~/types/site'
import { useToast } from 'primevue/usetoast'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const toast = useToast()
const s = ref<AdminSettings>()
const saving = ref(false)

const dayNames: Record<Day, string> = { Monday: 'Thứ 2', Tuesday: 'Thứ 3', Wednesday: 'Thứ 4', Thursday: 'Thứ 5', Friday: 'Thứ 6', Saturday: 'Thứ 7', Sunday: 'Chủ nhật' }
const ownerNames = computed({
  get: () => s.value?.ownerReviewerNames.join(', ') ?? '',
  set: (v: string) => { if (s.value) s.value.ownerReviewerNames = v.split(',').map(x => x.trim()).filter(Boolean) },
})
const showSeoCta = ref(false)
const showMapTech = ref(false)
const showOwnerFilter = ref(false)
// Time inputs give "HH:mm"; the API stores "HH:mm:ss".
const hhmm = (t: string | null) => t?.slice(0, 5) ?? ''
const toTime = (v: string) => (v ? `${v}:00` : null)

onMounted(async () => {
  const data = await api.get<AdminSettings>('settings')
  data.ctaText ??= emptyText()
  data.pageTitle ??= emptyText()
  data.aboutStory ??= emptyText()
  data.aboutPhilosophy ??= emptyText()
  data.facilitiesNote ??= emptyText()
  data.heroSlides ??= []
  data.seasons ??= []
  s.value = data
})

const inspector = useInspector()
watchEffect(() => {
  const v = s.value
  const one = (ok: boolean) => (ok ? 1 : 0)
  inspector.value = {
    previewPath: '/lien-he',
    previewLabel: 'trang Liên hệ',
    stats: v
      ? [
          { label: 'Kênh liên hệ có nhãn', value: v.contacts.filter(c => c.label?.vi?.trim()).length, total: v.contacts.length },
          { label: 'Hình ảnh chính', value: one(!!v.logoUrl) + one(v.heroSlides.length > 0) + one(!!v.shareImageUrl), total: 3 },
          { label: 'Ngày có giờ mở cửa', value: v.openingHours.filter(h => h.opens).length, total: 7 },
          ...translationStats([v.tagline, v.address]),
        ]
      : [],
    selected: null,
    tips: [
      'Nhãn liên hệ (vd. "HLV Cương") giúp khách biết đang gọi cho ai.',
      'Thông báo đầu trang tự ẩn sau ngày kết thúc, không cần nhớ tắt.',
      'Lưu xong, khung xem trước bên trên tự tải lại.',
    ],
  }
})

async function save() {
  if (!s.value) return
  saving.value = true
  try {
    const clean = (t: typeof s.value.ctaText) => (t?.vi?.trim() ? t : null)
    const body = {
      ...s.value,
      ctaText: clean(s.value.ctaText),
      pageTitle: clean(s.value.pageTitle),
      aboutStory: clean(s.value.aboutStory),
      aboutPhilosophy: clean(s.value.aboutPhilosophy),
      facilitiesNote: clean(s.value.facilitiesNote),
    }
    const saved = await api.put<AdminSettings>('settings', body)
    s.value = {
      ...saved,
      ctaText: saved.ctaText ?? emptyText(),
      pageTitle: saved.pageTitle ?? emptyText(),
      aboutStory: saved.aboutStory ?? emptyText(),
      aboutPhilosophy: saved.aboutPhilosophy ?? emptyText(),
      facilitiesNote: saved.facilitiesNote ?? emptyText(),
    }
    toast.add({ severity: 'success', summary: 'Đã lưu thông tin chung', life: 2500 })
  }
  finally { saving.value = false }
}
</script>

<template>
  <form v-if="s" class="page" @submit.prevent="save">
    <header class="page__head">
      <div>
        <h1>Thông tin chung</h1>
        <p class="muted">Tên, khẩu hiệu, liên hệ, địa chỉ, giờ mở cửa và hình ảnh chính của trang.</p>
      </div>
      <div class="page__actions">
        <PButton type="submit" label="Lưu thay đổi" :loading="saving"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
      </div>
    </header>

    <div v-if="s.needsConfirmation" class="confirm-banner">
      <Icon name="ph:seal-question-duotone" />
      <p>Thông tin trên trang này được lấy từ Facebook và Google Maps. Xem qua từng mục bên dưới; nếu đúng hết, bấm <strong>Đúng rồi</strong>. Nếu cần sửa, sửa xong bấm Lưu.</p>
      <PButton label="Đúng rồi" size="small" :loading="saving" @click="s.needsConfirmation = false; save()"><template #icon><Icon name="ph:check-bold" /></template></PButton>
    </div>

    <section class="panel">
      <h2><Icon name="ph:sparkle-duotone" /> Tên & khẩu hiệu</h2>
      <div class="form-grid form-grid--2">
        <AdminField label="Tên phòng tập" required><PInputText v-model="s.brandName" fluid /></AdminField>
        <AdminField label="Năm thành lập"><PInputNumber v-model="s.foundedYear" :use-grouping="false" :min="2000" :max="2100" fluid /></AdminField>
        <LocalizedField v-model="s.tagline" label="Khẩu hiệu trên ảnh bìa" required multiline :rows="2" class="span-all" hint="Câu đầu tiên là tiêu đề lớn; phần sau hiện ở dòng chữ nghiêng màu đồng." />
      </div>

      <div class="adv-section">
        <div class="adv-head">
          <h3><Icon name="ph:sliders-horizontal-duotone" /> Chữ nút chính & tiêu đề tab trình duyệt</h3>
          <PButton :label="showSeoCta ? 'Thu gọn' : 'Tùy chỉnh thêm'" size="small" severity="secondary" outlined @click="showSeoCta = !showSeoCta">
            <template #icon><Icon :name="showSeoCta ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
          </PButton>
        </div>
        <ul class="summary-list">
          <li>
            <Icon name="ph:browser-duotone" />
            <div>
              <strong>Hiển thị mặc định:</strong>
              Nút chính "{{ s.ctaText?.vi?.trim() || 'Đăng ký tập trải nghiệm miễn phí' }}" · Tab "{{ s.brandName || 'The Fit' }} – {{ s.pageTitle?.vi?.trim() || 'Phòng tập Gym & Pilates riêng tư' }}".
            </div>
          </li>
        </ul>
        <div v-if="showSeoCta" class="adv-body">
          <div class="form-grid form-grid--2">
            <LocalizedField v-model="s.ctaText" label="Chữ trên nút chính" hint="Để trống để dùng mặc định: &quot;Đăng ký tập trải nghiệm miễn phí&quot;." />
            <LocalizedField v-model="s.pageTitle" label="Mô tả ngắn trên tab trình duyệt & Google" :hint="`Hiện sau tên phòng tập: &quot;${s.brandName || 'The Fit'} – ${s.pageTitle?.vi?.trim() || 'Phòng tập Gym & Pilates riêng tư'}&quot;. Nên dưới 40 ký tự. Để trống để dùng mặc định.`" />
          </div>
        </div>
      </div>
    </section>

    <section class="panel">
      <h2><Icon name="ph:book-open-duotone" /> Giới thiệu & cơ sở vật chất</h2>
      <div class="form-grid">
        <LocalizedField v-model="s.aboutStory!" label="Câu chuyện về The Fit" multiline :rows="3" />
        <LocalizedField v-model="s.aboutPhilosophy!" label="Triết lý hướng dẫn" multiline :rows="2" />
        <LocalizedField v-model="s.facilitiesNote!" label="Cơ sở vật chất & máy móc" multiline :rows="2" hint="Ví dụ: máy nhập khẩu Impulse, Joinder." />
      </div>
    </section>

    <section class="panel">
      <h2><Icon name="ph:address-book-duotone" /> Liên hệ & mạng xã hội</h2>
      <p class="muted">Thêm bao nhiêu số tuỳ ý (hotline, từng HLV…). Nhãn giúp khách biết gọi ai. "Chính" là số dùng cho nút Gọi / Zalo nổi bật.</p>
      <ContactsEditor v-model="s.contacts" />
    </section>

    <section class="panel">
      <h2><Icon name="ph:map-pin-duotone" /> Địa chỉ & bản đồ</h2>
      <div class="form-grid">
        <LocalizedField v-model="s.address" label="Địa chỉ" required multiline :rows="2" />
      </div>

      <div class="adv-section">
        <div class="adv-head">
          <h3><Icon name="ph:compass-duotone" /> Toạ độ GPS & link nhúng bản đồ</h3>
          <PButton :label="showMapTech ? 'Thu gọn' : 'Tùy chỉnh thêm'" size="small" severity="secondary" outlined @click="showMapTech = !showMapTech">
            <template #icon><Icon :name="showMapTech ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
          </PButton>
        </div>
        <ul class="summary-list">
          <li>
            <Icon name="ph:map-trifold-duotone" />
            <div>
              <strong>Bản đồ hiện tại:</strong>
              Toạ độ <strong>{{ s.latitude }}, {{ s.longitude }}</strong> · {{ s.googleMapsUrl ? 'Đã gắn link chỉ đường Google Maps' : 'Chưa có link Google Maps' }}<template v-if="s.mapEmbedUrl"> · Có link nhúng riêng</template>.
            </div>
          </li>
        </ul>
        <div v-if="showMapTech" class="adv-body">
          <div class="form-grid form-grid--2">
            <AdminField label="Vĩ độ (latitude)"><PInputNumber v-model="s.latitude" :min-fraction-digits="4" :max-fraction-digits="7" fluid /></AdminField>
            <AdminField label="Kinh độ (longitude)"><PInputNumber v-model="s.longitude" :min-fraction-digits="4" :max-fraction-digits="7" fluid /></AdminField>
            <AdminField label="Link Google Maps" hint="Link mở chỉ đường trên Google Maps."><PInputText v-model="s.googleMapsUrl" fluid /></AdminField>
            <AdminField label="Link nhúng bản đồ (không bắt buộc)" hint="Để trống thì tự tạo từ vĩ độ / kinh độ."><PInputText v-model="s.mapEmbedUrl" fluid /></AdminField>
          </div>
        </div>
      </div>
    </section>

    <section class="panel">
      <h2><Icon name="ph:clock-duotone" /> Giờ mở cửa hằng tuần</h2>
      <table class="list">
        <tbody>
          <tr v-for="h in s.openingHours" :key="h.day">
            <td>{{ dayNames[h.day] }}</td>
            <td><label class="flag-row"><PCheckbox :model-value="!h.opens" binary @update:model-value="(closed: boolean) => { h.opens = closed ? null : '07:00:00'; h.closes = closed ? null : '21:00:00' }" /> Nghỉ</label></td>
            <td><PInputText type="time" :model-value="hhmm(h.opens)" :disabled="!h.opens" @update:model-value="h.opens = toTime($event ?? '')" /></td>
            <td><PInputText type="time" :model-value="hhmm(h.closes)" :disabled="!h.opens" @update:model-value="h.closes = toTime($event ?? '')" /></td>
          </tr>
        </tbody>
      </table>
      <p class="muted">Ngày lễ, ngày nghỉ đột xuất: thêm ở trang <NuxtLink to="/admin/lich-tap">Lịch tập → Ngày đặc biệt</NuxtLink>.</p>
    </section>

    <section class="panel">
      <h2><Icon name="ph:megaphone-simple-duotone" /> Thông báo trên đầu trang</h2>
      <label class="flag-row"><PToggleSwitch v-model="s.announcementEnabled" /> Hiện thông báo</label>
      <div class="form-grid form-grid--2">
        <LocalizedField v-model="s.announcement" label="Nội dung" multiline :rows="2" class="span-all" hint="Ví dụ: lịch nghỉ Tết, khuyến mãi tháng này." />
        <AdminField label="Hiện từ ngày" hint="Để trống: hiện ngay."><PInputText v-model="s.announcementFrom" type="date" fluid /></AdminField>
        <AdminField label="Ẩn sau ngày" hint="Để trống: hiện đến khi tắt."><PInputText v-model="s.announcementUntil" type="date" fluid /></AdminField>
      </div>
    </section>

    <section class="panel">
      <h2><Icon name="ph:calendar-star-duotone" /> Giao diện theo mùa</h2>
      <p class="muted">Trang chủ tự trang trí và hiện lời chúc ngày lễ trên ảnh bìa, không cần nhớ bật tắt. Thanh thông báo để dành cho tin cần biết như nghỉ lễ, đổi giờ. Bấm Tùy chỉnh để đổi ngày, lời chúc hoặc hiệu ứng. Đổi xong nhớ bấm Lưu thay đổi.</p>
      <SeasonsEditor v-model="s.seasons" />
    </section>

    <section class="panel">
      <h2><Icon name="ph:image-duotone" /> Hình ảnh chính</h2>
      <HeroSlidesEditor v-model="s.heroSlides" v-model:seconds="s.heroSlideSeconds" />
      <hr class="hs-divider">
      <div class="form-grid form-grid--2">
        <ImagePicker v-model="s.logoUrl" label="Logo" round hint="Hiện ở đầu trang và làm biểu tượng tab trình duyệt. Nên dùng ảnh vuông." />
        <ImagePicker v-model="s.shareImageUrl" label="Ảnh khi chia sẻ link" hint="Hiện khi gửi link trang qua Zalo / Facebook. Nên dùng tỉ lệ 1.91:1 (vd. 1200×630)." />
      </div>
    </section>

    <section class="panel">
      <h2><Icon name="ph:star-duotone" /> Đánh giá Google</h2>
      <div class="form-grid form-grid--2">
        <AdminField label="Điểm trung bình"><PInputNumber v-model="s.googleRating" :min="1" :max="5" :min-fraction-digits="1" :max-fraction-digits="1" fluid /></AdminField>
        <AdminField label="Số lượt đánh giá"><PInputNumber v-model="s.googleReviewCount" :min="0" fluid /></AdminField>
        <AdminField label="Cập nhật ngày" hint="Ngày bạn chép điểm từ Google Maps. Trang hiện &quot;cập nhật dd/mm/yyyy&quot; cạnh điểm.">
          <div class="date-row">
            <PInputText v-model="s.googleRatingUpdatedOn" type="date" fluid />
            <PButton label="Hôm nay" severity="secondary" outlined size="small" @click="s.googleRatingUpdatedOn = vnToday()" />
          </div>
        </AdminField>
        <AdminField label="Xem điểm hiện tại" hint="Mở Google Maps, đọc điểm và số lượt rồi nhập vào hai ô bên trên.">
          <a :href="s.googleMapsUrl" target="_blank" rel="noopener" class="maps-link"><Icon name="simple-icons:google" /> Mở trang Google Maps của phòng tập</a>
        </AdminField>
      </div>

      <div class="adv-section">
        <div class="adv-head">
          <h3><Icon name="ph:user-minus-duotone" /> Lọc đánh giá của chủ & nhân viên</h3>
          <PButton :label="showOwnerFilter ? 'Thu gọn' : 'Tùy chỉnh thêm'" size="small" severity="secondary" outlined @click="showOwnerFilter = !showOwnerFilter">
            <template #icon><Icon :name="showOwnerFilter ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
          </PButton>
        </div>
        <ul class="summary-list">
          <li>
            <Icon name="ph:eye-slash-duotone" />
            <div>
              <strong>Lọc đánh giá nội bộ:</strong>
              {{ s.ownerReviewerNames.length ? `Đang ẩn đánh giá từ ${s.ownerReviewerNames.length} tên (${s.ownerReviewerNames.join(', ')}).` : 'Chưa ẩn tên nhân viên nào.' }}
            </div>
          </li>
        </ul>
        <div v-if="showOwnerFilter" class="adv-body">
          <AdminField label="Tên của chủ / nhân viên trên Google, Facebook" hint="Đánh giá do những tên này viết sẽ không hiện trên trang. Cách nhau bằng dấu phẩy.">
            <PInputText v-model="ownerNames" fluid />
          </AdminField>
        </div>
      </div>
    </section>

    <section class="panel">
      <label class="flag-row"><PCheckbox v-model="s.needsConfirmation" binary /> Vẫn cần kiểm tra lại</label>
      <div class="page__actions">
        <PButton type="submit" label="Lưu thay đổi" :loading="saving"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
      </div>
    </section>
  </form>
</template>

<style scoped>
/* Opening hours: the time boxes narrow on phones instead of pushing the page wider than the screen. */
@media (max-width: 599px) { .list { table-layout: fixed; width: 100%; } .list td { padding-inline: 0.2rem; } .list td:nth-child(n + 3) { width: 28%; } .list :deep(input[type='time']) { width: 100%; min-width: 0; padding-inline: 0.4rem; } .list :deep(input[type='time']::-webkit-calendar-picker-indicator) { display: none; } }
.date-row { display: flex; gap: 0.5rem; align-items: center; }
.hs-divider { border: 0; border-top: 1px dashed var(--line); margin: 1.25rem 0; }
.date-row .p-button { white-space: nowrap; flex-shrink: 0; }
.confirm-banner { display: flex; align-items: center; gap: 0.85rem; padding: 0.85rem 1rem; border-radius: 8px; background: color-mix(in srgb, #b7791f 10%, var(--surface)); border: 1px solid color-mix(in srgb, #b7791f 40%, var(--line)); }
.confirm-banner > .iconify { font-size: 1.6rem; color: #b7791f; flex-shrink: 0; }
.confirm-banner p { flex: 1; font-size: 0.92rem; }
.maps-link { display: inline-flex; align-items: center; gap: 0.4rem; padding-top: 0.5rem; }
</style>
