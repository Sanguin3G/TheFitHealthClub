<script setup lang="ts">
import type { AdminProblemReport, AdminRequest, ReportStatus, RequestStatus } from '~/types/admin'

// Inbox: "Hỏi tư vấn" messages to follow up, and problem reports from visitors.
// Phone numbers are masked until "Hiện" (screens get shared and photographed).
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const route = useRoute()
const router = useRouter()
const { refresh } = useAdminCounts()
const tab = computed(() => (route.query.tab === 'bao-loi' ? 'reports' : 'requests'))
const setTab = (t: 'requests' | 'reports') => router.replace({ query: t === 'reports' ? { tab: 'bao-loi' } : {} })

const requests = ref<AdminRequest[]>([])
const reports = ref<AdminProblemReport[]>([])
const showClosed = ref(false)
onMounted(async () => {
  ;[requests.value, reports.value] = await Promise.all([
    api.get<AdminRequest[]>('contact-requests'), api.get<AdminProblemReport[]>('problem-reports'),
  ])
})

const requestStatuses: { value: RequestStatus, label: string, icon: string }[] = [
  { value: 'New', label: 'Mới', icon: 'ph:circle-dashed' },
  { value: 'Contacted', label: 'Đã liên hệ', icon: 'ph:phone-call-duotone' },
  { value: 'Joined', label: 'Đã đăng ký tập', icon: 'ph:handshake-duotone' },
  { value: 'Closed', label: 'Đóng', icon: 'ph:archive-duotone' },
]
const timeLabels: Record<string, string> = {
  any: 'Lúc nào cũng được',
  morning: 'Sáng (8:00–12:00)',
  afternoon: 'Chiều (12:00–17:00)',
  evening: 'Tối (17:00–21:00)',
}
const disciplineLabels: Record<string, string> = {
  'gym-1-1': 'Gym 1:1',
  'pilates-1-1': 'Pilates 1:1',
}
const activeExportDataset = computed(() => (tab.value === 'reports' ? 'problem-reports' : 'contact-requests'))
const reportStatuses: { value: ReportStatus, label: string }[] = [
  { value: 'New', label: 'Mới' }, { value: 'Fixed', label: 'Đã sửa' }, { value: 'Ignored', label: 'Bỏ qua' },
]
const openRequests = computed(() => requests.value.filter(r => showClosed.value || r.status === 'New' || r.status === 'Contacted'))
const openReports = computed(() => reports.value.filter(r => showClosed.value || r.status === 'New'))
const newRequests = computed(() => requests.value.filter(r => r.status === 'New').length)
const newReports = computed(() => reports.value.filter(r => r.status === 'New').length)

const when = (iso: string) => new Date(iso).toLocaleString('vi-VN', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit', year: 'numeric' })
const ago = (iso: string) => {
  const h = (Date.now() - new Date(iso).getTime()) / 3_600_000
  return h < 1 ? 'vừa xong' : h < 24 ? `${Math.floor(h)} giờ trước` : `${Math.floor(h / 24)} ngày trước`
}
const zaloLink = (phone: string) => `https://zalo.me/${phone.replace(/\D/g, '').replace(/^84/, '0')}`

async function updateRequest(r: AdminRequest, patch: Partial<AdminRequest>) {
  const saved = await api.put<AdminRequest>(`contact-requests/${r.id}`, { status: patch.status ?? r.status, adminNote: patch.adminNote ?? r.adminNote })
  requests.value = requests.value.map(x => (x.id === r.id ? saved : x))
  refresh()
}
async function updateReport(r: AdminProblemReport, status: ReportStatus) {
  const saved = await api.put<AdminProblemReport>(`problem-reports/${r.id}`, { status, adminNote: r.adminNote })
  reports.value = reports.value.map(x => (x.id === r.id ? saved : x))
  refresh()
}

const inspector = useInspector()
watchEffect(() => {
  const r = requests.value
  inspector.value = {
    stats: [
      { label: 'Yêu cầu đã liên hệ', value: r.filter(x => x.status !== 'New').length, total: r.length },
      { label: 'Khách đã đăng ký tập', value: r.filter(x => x.status === 'Joined').length, total: r.length },
      { label: 'Báo lỗi đã xử lý', value: reports.value.filter(x => x.status !== 'New').length, total: reports.value.length },
    ],
    selected: null,
    tips: [
      'Gọi hoặc nhắn Zalo trong ngày giúp khách dễ đăng ký hơn.',
      'Đánh dấu "Đã đăng ký tập" để biết trang web mang lại bao nhiêu hội viên.',
      'Báo lỗi đã được gửi email cho người phát triển; đánh dấu "Đã sửa" khi xong.',
    ],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Hộp thư</h1>
        <p class="muted">Khách hỏi tư vấn từ trang Bảng giá, và báo lỗi từ khách xem trang web.</p>
      </div>
      <div class="page__actions">
        <a :href="`/api/admin/exports/${activeExportDataset}?format=xlsx`" class="dl-btn"><Icon name="ph:file-xls-duotone" /> Xuất Excel</a>
        <a :href="`/api/admin/exports/${activeExportDataset}?format=csv`" class="dl-btn"><Icon name="ph:file-csv-duotone" /> CSV</a>
        <label class="flag-row"><PToggleSwitch v-model="showClosed" /> Hiện cả mục đã xong</label>
      </div>
    </header>

    <div class="tabbar" role="tablist">
      <button type="button" role="tab" :aria-selected="tab === 'requests'" @click="setTab('requests')">
        <Icon name="ph:chat-circle-text-duotone" /> Yêu cầu tư vấn <span v-if="newRequests" class="chip chip--warn">{{ newRequests }} mới</span>
      </button>
      <button type="button" role="tab" :aria-selected="tab === 'reports'" @click="setTab('reports')">
        <Icon name="ph:bug-beetle-duotone" /> Báo lỗi <span v-if="newReports" class="chip chip--warn">{{ newReports }} mới</span>
      </button>
    </div>

    <!-- Requests -->
    <section v-if="tab === 'requests'" class="panel">
      <AdminEmpty v-if="!openRequests.length" tone="good" icon="ph:phone-call-duotone" title="Không có khách nào đang chờ" text="Khách gửi từ nút &quot;Đăng ký tập thử&quot; hoặc &quot;Hỏi về gói này&quot; trên trang web sẽ hiện ở đây." />
      <article v-for="r in openRequests" :key="r.id" class="item" :class="{ 'item--new': r.status === 'New' }">
        <div class="item__head">
          <strong>{{ r.name }}</strong>
          <span v-if="r.discipline && disciplineLabels[r.discipline]" class="chip chip--warn">{{ disciplineLabels[r.discipline] }}</span>
          <span class="chip">{{ r.preferredContact === 'zalo' ? 'Muốn nhắn Zalo' : 'Muốn được gọi' }}</span>
          <span v-if="r.preferredTime && timeLabels[r.preferredTime]" class="chip"><Icon name="ph:clock-duotone" /> {{ timeLabels[r.preferredTime] }}</span>
          <span v-if="r.language !== 'vi'" class="chip">{{ r.language === 'en' ? 'English' : '中文' }}</span>
          <span class="muted item__time" :title="when(r.createdAt)">{{ ago(r.createdAt) }}</span>
        </div>
        <p v-if="r.address" class="item__topic muted"><Icon name="ph:map-pin-duotone" /> {{ r.address }}</p>
        <p v-if="r.topic" class="item__topic"><Icon name="ph:tag-duotone" /> {{ r.topic }}</p>
        <p v-if="r.message" class="item__msg">"{{ r.message }}"</p>
        <div class="item__row">
          <MaskedValue :value="r.phone" />
          <a :href="`tel:${r.phone}`" class="item__act"><Icon name="ph:phone-duotone" /> Gọi</a>
          <a :href="zaloLink(r.phone)" target="_blank" rel="noopener" class="item__act"><Icon name="simple-icons:zalo" size="1.3em" /> Nhắn Zalo</a>
        </div>
        <div class="item__row">
          <PSelect :model-value="r.status" :options="requestStatuses" option-label="label" option-value="value" size="small" @update:model-value="(v: RequestStatus) => updateRequest(r, { status: v })">
            <template #option="{ option }"><span class="opt"><Icon :name="option.icon" /> {{ option.label }}</span></template>
          </PSelect>
          <PInputText :model-value="r.adminNote ?? ''" placeholder="Ghi chú riêng (vd. hẹn tập thử thứ 7)" size="small" class="item__note" @change="(e: Event) => updateRequest(r, { adminNote: (e.target as HTMLInputElement).value })" />
        </div>
      </article>
    </section>

    <!-- Problem reports -->
    <section v-else class="panel">
      <AdminEmpty v-if="!openReports.length" tone="good" icon="ph:bug-beetle-duotone" title="Không có báo lỗi nào" text="Khách gửi từ link &quot;Báo lỗi trang web&quot; ở cuối mỗi trang." />
      <article v-for="r in openReports" :key="r.id" class="item" :class="{ 'item--new': r.status === 'New' }">
        <div class="item__head">
          <span class="chip">{{ r.source === 'admin' ? 'Từ trang quản trị' : 'Từ khách' }}</span>
          <span v-if="r.errorCode" class="chip chip--warn">Mã lỗi {{ r.errorCode }}</span>
          <span class="muted item__time" :title="when(r.createdAt)">{{ ago(r.createdAt) }}</span>
        </div>
        <p class="item__msg">{{ r.description }}</p>
        <div v-if="r.screenshotUrls.length" class="shots">
          <a v-for="u in r.screenshotUrls" :key="u" :href="u" target="_blank"><img :src="u" alt="Ảnh chụp màn hình"></a>
        </div>
        <div class="item__row">
          <a v-if="r.pageUrl" :href="r.pageUrl" target="_blank" rel="noopener" class="item__act"><Icon name="ph:link" /> Trang bị lỗi</a>
          <MaskedValue v-if="r.contact" :value="r.contact" />
        </div>
        <details class="item__tech">
          <summary>Chi tiết kỹ thuật</summary>
          <p>{{ r.pageUrl }}<br>{{ r.userAgent }}<br>{{ when(r.createdAt) }}</p>
        </details>
        <div class="item__row">
          <PSelectButton :model-value="r.status" :options="reportStatuses" option-label="label" option-value="value" size="small" :allow-empty="false" @update:model-value="(v: ReportStatus) => updateReport(r, v)" />
        </div>
      </article>
    </section>
  </div>
</template>

<style scoped>
.item { display: grid; gap: 0.45rem; padding: 0.9rem 0.25rem; border-bottom: 1px solid var(--line); }
.item:last-child { border-bottom: 0; }
.item--new { box-shadow: 3px 0 0 var(--accent) inset; padding-left: 0.85rem; }
.item__head { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.item__time { margin-left: auto; font-size: 0.82rem; }
.item__topic { display: flex; align-items: center; gap: 0.35rem; font-size: 0.92rem; }
.item__msg { font-size: 0.95rem; max-width: 70ch; white-space: pre-wrap; }
.item__row { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 1rem; }
.item__act { display: inline-flex; align-items: center; gap: 0.3rem; font-size: 0.9rem; }
.item__note { flex: 1; min-width: 14rem; }
.item__tech { font-size: 0.8rem; color: var(--muted); }
.item__tech summary { cursor: pointer; }
.item__tech p { margin-top: 0.3rem; word-break: break-all; }
.shots { display: flex; gap: 0.5rem; }
.shots img { width: 6rem; height: 4.5rem; object-fit: cover; border-radius: 6px; border: 1px solid var(--line); }
.opt { display: inline-flex; align-items: center; gap: 0.4rem; }
.dl-btn { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.85rem; padding: 0.4rem 0.7rem; border: 1px solid var(--line); border-radius: 6px; background: var(--surface); color: var(--text); text-decoration: none; }
.dl-btn:hover { border-color: var(--accent); }
</style>
