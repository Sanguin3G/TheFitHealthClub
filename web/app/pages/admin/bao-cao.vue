<script setup lang="ts">
import { useToast } from 'primevue/usetoast'
import type { AdminReportPreview, AdminReportSettings } from '~/types/admin'
import type { Day } from '~/types/site'

// Reports & exports: live weekly/monthly summary, Excel (.xlsx) & CSV downloads,
// and customizable scheduled email reports for Mr Cương and Ms Nguyên.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const toast = useToast()

const period = ref<'weekly' | 'monthly'>('weekly')
const preview = ref<AdminReportPreview>()
const settings = ref<AdminReportSettings>()
const saving = ref(false)
const sending = ref<'weekly' | 'monthly' | null>(null)
const exportFrom = ref('')
const exportTo = ref('')
const showReportContent = ref(false)

const reportIncludedCount = computed(() => {
  const s = settings.value
  if (!s) return 0
  return [
    s.includeVisits, s.includeEnquiries, s.includeReviews,
    s.includeSchedule, s.includeAlertsAndReports, s.includeContentChecklist, s.attachSpreadsheet,
  ].filter(Boolean).length
})

async function loadPreview() {
  preview.value = await api.get<AdminReportPreview>(`reports/preview?period=${period.value}`)
}

onMounted(async () => {
  ;[settings.value, preview.value] = await Promise.all([
    api.get<AdminReportSettings>('reports/settings'),
    api.get<AdminReportPreview>(`reports/preview?period=${period.value}`),
  ])
})
watch(period, loadPreview)

const weekdays: { value: Day, label: string }[] = [
  { value: 'Monday', label: 'Thứ 2' },
  { value: 'Tuesday', label: 'Thứ 3' },
  { value: 'Wednesday', label: 'Thứ 4' },
  { value: 'Thursday', label: 'Thứ 5' },
  { value: 'Friday', label: 'Thứ 6' },
  { value: 'Saturday', label: 'Thứ 7' },
  { value: 'Sunday', label: 'Chủ nhật' },
]
const monthDays = Array.from({ length: 28 }, (_, i) => ({ value: i + 1, label: `Ngày ${i + 1}` }))
const hours = Array.from({ length: 17 }, (_, i) => ({ value: i + 6, label: `${String(i + 6).padStart(2, '0')}:00` }))

async function saveSettings() {
  if (!settings.value) return
  saving.value = true
  try {
    settings.value = await api.put<AdminReportSettings>('reports/settings', settings.value)
    toast.add({ severity: 'success', summary: 'Đã lưu cài đặt báo cáo', life: 2500 })
  }
  finally { saving.value = false }
}

async function sendNow(which: 'weekly' | 'monthly') {
  if (!settings.value) return
  sending.value = which
  try {
    const res = await api.post<{ sent: boolean, count: number }>('reports/send', {
      period: which,
      recipients: settings.value.recipients,
    })
    toast.add({
      severity: 'success',
      summary: `Đã gửi báo cáo ${which === 'weekly' ? 'tuần' : 'tháng'}`,
      detail: `Đã gửi tới ${res.count} địa chỉ email.`,
      life: 4000,
    })
  }
  finally { sending.value = null }
}

const exportUrl = (dataset: string, format: 'xlsx' | 'csv') => {
  const q = new URLSearchParams({ format })
  if (exportFrom.value) q.set('from', exportFrom.value)
  if (exportTo.value) q.set('to', exportTo.value)
  return `/api/admin/exports/${dataset}?${q.toString()}`
}

const datasets = [
  { key: 'summary', name: 'Báo cáo tổng hợp (3 sheet)', desc: 'Tổng quan hiệu quả, yêu cầu tư vấn (che bớt SĐT) và đánh giá.' },
  { key: 'contact-requests', name: 'Danh sách khách hỏi tư vấn', desc: 'Đầy đủ tên, SĐT, kênh liên hệ, khung giờ, gói quan tâm và ghi chú.' },
  { key: 'reviews', name: 'Danh sách đánh giá', desc: 'Đánh giá từ Google, Facebook, trang web kèm trạng thái duyệt.' },
  { key: 'problem-reports', name: 'Danh sách báo lỗi trang web', desc: 'Mô tả lỗi, mã lỗi, trang gặp lỗi và trạng thái xử lý.' },
  { key: 'schedule', name: 'Lịch lớp nhóm hằng tuần', desc: 'Toàn bộ lớp mẫu, HLV, giờ học và sức chứa.' },
]

const deltaText = computed(() => {
  if (!preview.value) return ''
  const diff = preview.value.totalEnquiries - preview.value.previousEnquiries
  if (diff === 0) return 'bằng kỳ trước'
  return diff > 0 ? `tăng ${diff} so với kỳ trước` : `giảm ${Math.abs(diff)} so với kỳ trước`
})

const statusSegments = computed(() => {
  const p = preview.value
  if (!p) return []
  const items = [
    { label: 'Mới', count: p.newEnquiries, color: '#d97706' },
    { label: 'Đã liên hệ', count: p.contactedEnquiries, color: '#2563eb' },
    { label: 'Đã đăng ký tập', count: p.joinedEnquiries, color: '#2d634d' },
    { label: 'Đóng', count: p.closedEnquiries, color: '#6b7280' },
  ]
  const total = Math.max(items.reduce((n, x) => n + x.count, 0), 1)
  return items.map(x => ({ ...x, pct: Math.round((x.count / total) * 100) }))
})

const maxTopPage = computed(() => Math.max(...(preview.value?.topPages.map(p => p.count) ?? [1]), 1))

const inspector = useInspector()
watchEffect(() => {
  const p = preview.value
  inspector.value = {
    stats: p
      ? [
          { label: 'Khách đã đăng ký tập', value: p.joinedEnquiries, total: Math.max(p.totalEnquiries, 1) },
          { label: 'Nội dung đã kiểm tra', value: p.contentCompletionPercent, total: 100 },
        ]
      : [],
    selected: null,
    tips: [
      'Có thể thêm nhiều email (ví dụ email của anh Cương và chị Nguyên) để nhận báo cáo cùng lúc.',
      'Báo cáo gửi qua email đính kèm file Excel có che bớt số điện thoại để bảo mật.',
      'Tải trực tiếp tại mục Xuất file sẽ có đầy đủ số điện thoại để tiện chăm sóc khách.',
    ],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Báo cáo & xuất file</h1>
        <p class="muted">Xem kết quả trang web, tải file Excel / CSV và cài đặt gửi báo cáo tuần, tháng qua email.</p>
      </div>
    </header>

    <!-- 1. Live summary -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:chart-line-up-duotone" /> Tổng quan kết quả</h2>
        <div class="tabbar" role="tablist">
          <button type="button" role="tab" :aria-selected="period === 'weekly'" @click="period = 'weekly'">7 ngày qua</button>
          <button type="button" role="tab" :aria-selected="period === 'monthly'" @click="period = 'monthly'">30 ngày qua</button>
        </div>
      </div>

      <template v-if="preview">
        <div class="ov-meta">
          <span class="muted">{{ preview.periodLabel }}</span>
          <span class="chip">{{ preview.activeWeeklySlots }} lớp/tuần</span>
        </div>

        <!-- 4 KPI highlight cards -->
        <div class="ov-kpis">
          <div class="ov-kpi">
            <div class="ov-kpi__top">
              <span class="ov-kpi__label"><Icon name="ph:eye-duotone" /> Lượt xem trang</span>
              <span class="chip">{{ preview.previousPageViews ? `Kỳ trước ${preview.previousPageViews}` : 'Kỳ đầu' }}</span>
            </div>
            <strong class="ov-kpi__val">{{ preview.pageViews }}</strong>
            <span class="muted ov-kpi__sub">{{ preview.contactClicks }} lần bấm liên hệ (Zalo / Gọi)</span>
          </div>

          <div class="ov-kpi">
            <div class="ov-kpi__top">
              <span class="ov-kpi__label"><Icon name="ph:chat-circle-text-duotone" /> Yêu cầu tư vấn</span>
              <span class="chip" :class="preview.totalEnquiries > preview.previousEnquiries ? 'chip--good' : ''">{{ deltaText }}</span>
            </div>
            <strong class="ov-kpi__val">{{ preview.totalEnquiries }}</strong>
            <span class="muted ov-kpi__sub">{{ preview.joinedEnquiries }} đã đăng ký tập</span>
          </div>

          <div class="ov-kpi">
            <div class="ov-kpi__top">
              <span class="ov-kpi__label"><Icon name="ph:star-duotone" /> Đánh giá mới</span>
              <span v-if="preview.averageReviewRating" class="chip chip--good">{{ preview.averageReviewRating }}★</span>
            </div>
            <strong class="ov-kpi__val">{{ preview.totalReviewsInPeriod }}</strong>
            <span class="muted ov-kpi__sub">{{ preview.pendingReviews }} đánh giá đang chờ duyệt</span>
          </div>

          <div class="ov-kpi">
            <div class="ov-kpi__top">
              <span class="ov-kpi__label"><Icon name="ph:list-checks-duotone" /> Nội dung đã kiểm tra</span>
            </div>
            <strong class="ov-kpi__val">{{ preview.contentCompletionPercent }}%</strong>
            <div class="ov-bar" role="progressbar" :aria-valuenow="preview.contentCompletionPercent" aria-valuemin="0" aria-valuemax="100">
              <i :style="{ width: `${preview.contentCompletionPercent}%` }" />
            </div>
          </div>
        </div>

        <!-- 2-column visual breakdown -->
        <div class="ov-split">
          <div class="ov-card">
            <h3><Icon name="ph:funnel-duotone" /> Trạng thái tư vấn & ngôn ngữ</h3>
            <div v-if="statusSegments.some(s => s.count > 0)" class="ov-segbar" aria-label="Tỷ lệ trạng thái tư vấn">
              <i
                v-for="seg in statusSegments.filter(s => s.count > 0)"
                :key="seg.label"
                :style="{ width: `${seg.pct}%`, background: seg.color }"
                :title="`${seg.label}: ${seg.count}`"
              />
            </div>
            <div class="ov-pills">
              <span v-for="seg in statusSegments" :key="seg.label" class="ov-pill">
                <i class="ov-dot" :style="{ background: seg.color }" /> {{ seg.label }}: <strong>{{ seg.count }}</strong>
              </span>
            </div>
            <div class="ov-langs">
              <span class="muted">Ngôn ngữ:</span>
              <span class="chip">Tiếng Việt: {{ preview.enquiriesByLanguage.vi ?? 0 }}</span>
              <span class="chip">English: {{ preview.enquiriesByLanguage.en ?? 0 }}</span>
              <span class="chip">中文: {{ preview.enquiriesByLanguage.zh ?? 0 }}</span>
            </div>
          </div>

          <div class="ov-card">
            <h3><Icon name="ph:chart-bar-duotone" /> Trang xem nhiều nhất</h3>
            <ul v-if="preview.topPages.length" class="ov-bars">
              <li v-for="tp in preview.topPages" :key="tp.name">
                <div class="ov-bars__row">
                  <span>{{ tp.name }}</span>
                  <strong>{{ tp.count }}</strong>
                </div>
                <div class="ov-bars__track"><i :style="{ width: `${Math.round((tp.count / maxTopPage) * 100)}%` }" /></div>
              </li>
            </ul>
            <p v-else class="muted ov-empty">Chưa có lượt xem trang nào trong kỳ này.</p>
            <div v-if="preview.clicksByChannel.length || preview.topTopics.length" class="ov-langs">
              <span v-for="ch in preview.clicksByChannel" :key="ch.name" class="chip">{{ ch.name }}: {{ ch.count }}</span>
              <span v-for="tp in preview.topTopics" :key="tp.name" class="chip chip--good">{{ tp.name }} ({{ tp.count }})</span>
            </div>
          </div>
        </div>

        <!-- Compact operations strip -->
        <div class="ov-ops">
          <span>
            <Icon name="ph:calendar-dots-duotone" />
            14 ngày tới: <strong>{{ preview.upcomingChanges }}</strong> đổi lịch, <strong>{{ preview.upcomingClosures }}</strong> ngày nghỉ
          </span>
          <span><Icon name="ph:shield-check-duotone" /> Đã chặn <strong>{{ preview.spamBlockedInPeriod }}</strong> tin rác</span>
          <div class="ov-ops__links">
            <NuxtLink to="/admin/lich-tap">Mở lịch tập →</NuxtLink>
            <NuxtLink to="/admin/danh-gia">Duyệt đánh giá ({{ preview.pendingReviews }}) →</NuxtLink>
          </div>
        </div>
      </template>
    </section>

    <!-- 2. Exports -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:microsoft-excel-logo-duotone" /> Xuất file Excel (.xlsx) & CSV</h2>
        <div class="dates">
          <label>Từ ngày <input v-model="exportFrom" type="date" class="dinput"></label>
          <label>Đến ngày <input v-model="exportTo" type="date" class="dinput"></label>
        </div>
      </div>
      <table class="list">
        <tbody>
          <tr v-for="d in datasets" :key="d.key">
            <td>
              <strong>{{ d.name }}</strong><br>
              <span class="muted sub">{{ d.desc }}</span>
            </td>
            <td class="num">
              <div class="row-actions">
                <a :href="exportUrl(d.key, 'xlsx')" class="dl-btn"><Icon name="ph:file-xls-duotone" /> Excel (.xlsx)</a>
                <a :href="exportUrl(d.key, 'csv')" class="dl-btn"><Icon name="ph:file-csv-duotone" /> CSV</a>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>

    <!-- 3. Scheduled email reports -->
    <section v-if="settings" class="panel">
      <h2><Icon name="ph:envelope-simple-duotone" /> Báo cáo tự động qua email</h2>

      <PMessage v-if="preview && !preview.mailConfigured" severity="warn" :closable="false">
        <strong>Email chưa được cài</strong>, nên chưa gửi được báo cáo. Bạn vẫn có thể lưu danh sách email nhận báo cáo ngay bây giờ.
        <NuxtLink to="/admin/email">Xem trang Email</NuxtLink>
      </PMessage>

      <AdminField label="Danh sách email nhận báo cáo" hint="Ví dụ email của anh Cương và chị Nguyên. Bấm Thêm sau mỗi địa chỉ.">
        <AdminEmailList v-model="settings.recipients" />
      </AdminField>

      <div class="form-grid form-grid--2">
        <div class="sched-box">
          <label class="flag-row"><PToggleSwitch v-model="settings.weeklyEnabled" /> <strong>Gửi báo cáo hằng tuần</strong></label>
          <AdminField label="Gửi vào thứ">
            <PSelect v-model="settings.weeklyDay" :options="weekdays" option-label="label" option-value="value" :disabled="!settings.weeklyEnabled" fluid />
          </AdminField>
          <p v-if="settings.lastWeeklySentOn" class="muted sub">Lần gửi gần nhất: {{ settings.lastWeeklySentOn.split('-').reverse().join('/') }}</p>
        </div>

        <div class="sched-box">
          <label class="flag-row"><PToggleSwitch v-model="settings.monthlyEnabled" /> <strong>Gửi báo cáo hằng tháng</strong></label>
          <AdminField label="Gửi vào ngày">
            <PSelect v-model="settings.monthlyDay" :options="monthDays" option-label="label" option-value="value" :disabled="!settings.monthlyEnabled" fluid />
          </AdminField>
          <p v-if="settings.lastMonthlySentOn" class="muted sub">Lần gửi gần nhất: {{ settings.lastMonthlySentOn.split('-').reverse().join('/') }}</p>
        </div>
      </div>

      <div class="adv-section">
        <div class="adv-head">
          <h3><Icon name="ph:sliders-horizontal-duotone" /> Giờ gửi & nội dung trong email</h3>
          <PButton
            :label="showReportContent ? 'Thu gọn' : 'Tùy chỉnh thêm'"
            size="small"
            severity="secondary"
            outlined
            @click="showReportContent = !showReportContent"
          >
            <template #icon><Icon :name="showReportContent ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
          </PButton>
        </div>

        <ul class="summary-list">
          <li>
            <Icon name="ph:list-checks-duotone" />
            <div>
              <strong>Cài đặt hiện tại:</strong>
              Gửi lúc <strong>{{ String(settings.sendHour).padStart(2, '0') }}:00</strong> (giờ Việt Nam) · Gồm <strong>{{ reportIncludedCount }}/7</strong> mục ({{ settings.attachSpreadsheet ? 'có đính kèm file Excel' : 'không kèm Excel' }}).
            </div>
          </li>
        </ul>

        <div v-if="showReportContent" class="adv-body">
          <AdminField label="Giờ gửi (giờ Việt Nam)" class="hour-field">
            <PSelect v-model="settings.sendHour" :options="hours" option-label="label" option-value="value" fluid />
          </AdminField>

          <AdminField label="Nội dung có trong email">
            <div class="flag-row">
              <label><PCheckbox v-model="settings.includeVisits" binary /> Lượt xem trang & lần bấm liên hệ</label>
              <label><PCheckbox v-model="settings.includeEnquiries" binary /> Yêu cầu tư vấn & tỷ lệ đăng ký</label>
              <label><PCheckbox v-model="settings.includeReviews" binary /> Đánh giá mới & điểm Google</label>
              <label><PCheckbox v-model="settings.includeSchedule" binary /> Lịch lớp nhóm & ngày nghỉ</label>
              <label><PCheckbox v-model="settings.includeAlertsAndReports" binary /> Chặn tin rác & báo lỗi</label>
              <label><PCheckbox v-model="settings.includeContentChecklist" binary /> Tiến độ kiểm tra nội dung</label>
              <label><PCheckbox v-model="settings.attachSpreadsheet" binary /> Đính kèm file Excel (.xlsx)</label>
            </div>
          </AdminField>
        </div>
      </div>

      <div class="page__actions">
        <PButton label="Lưu cài đặt" :loading="saving" @click="saveSettings"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
        <PButton label="Gửi thử báo cáo tuần" severity="secondary" outlined :loading="sending === 'weekly'" @click="sendNow('weekly')"><template #icon><Icon name="ph:paper-plane-tilt" /></template></PButton>
        <PButton label="Gửi thử báo cáo tháng" severity="secondary" outlined :loading="sending === 'monthly'" @click="sendNow('monthly')"><template #icon><Icon name="ph:paper-plane-tilt" /></template></PButton>
      </div>
    </section>
  </div>
</template>

<style scoped>
.sub { font-size: 0.85rem; }
.ov-meta { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem; }
.ov-kpis { display: grid; grid-template-columns: repeat(4, minmax(0, 1fr)); row-gap: 1rem; }
@media (max-width: 1050px) { .ov-kpis { grid-template-columns: repeat(2, minmax(0, 1fr)); } .ov-kpi:nth-child(odd) { border-left: 0; padding-left: 0; } }
@media (max-width: 540px) { .ov-kpis { grid-template-columns: minmax(0, 1fr); } .ov-kpi { border-left: 0; padding-left: 0; } }
.ov-kpi { display: grid; gap: 0.35rem; align-content: start; padding: 0.1rem 1rem; border-left: 1px solid var(--line); min-width: 0; }
.ov-kpi:first-child { border-left: 0; padding-left: 0; }
.ov-kpi__top { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.35rem; }
.ov-kpi__label { display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.82rem; color: var(--muted); font-weight: 500; }
.ov-kpi__val { font-size: 1.7rem; font-weight: 700; line-height: 1.15; font-variant-numeric: tabular-nums; }
.ov-kpi__val small { font-size: 0.8rem; font-weight: 500; color: var(--muted); }
.ov-kpi__sub { font-size: 0.8rem; }
.ov-bar { height: 0.45rem; border-radius: 999px; background: var(--bg-alt); border: 1px solid var(--line); overflow: hidden; margin-top: 0.25rem; }
.ov-bar i { display: block; height: 100%; background: linear-gradient(90deg, var(--brand-hi), var(--accent)); transition: width 0.5s ease; }

.ov-split { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 0 2rem; }
@media (max-width: 820px) { .ov-split { grid-template-columns: minmax(0, 1fr); } }
.ov-card { display: grid; gap: 0.75rem; align-content: start; padding-top: 0.9rem; border-top: 1px solid var(--line); min-width: 0; }
.ov-card h3 { display: flex; align-items: center; gap: 0.4rem; font-size: 0.96rem; }
.ov-segbar { display: flex; height: 0.55rem; border-radius: 999px; overflow: hidden; background: var(--bg-alt); gap: 2px; }
.ov-segbar i { display: block; height: 100%; min-width: 6px; }
.ov-pills { display: flex; flex-wrap: wrap; gap: 0.45rem 0.9rem; font-size: 0.86rem; }
.ov-pill { display: inline-flex; align-items: center; gap: 0.35rem; }
.ov-dot { width: 0.55rem; height: 0.55rem; border-radius: 50%; display: inline-block; }
.ov-langs { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; padding-top: 0.25rem; border-top: 1px dashed var(--line); font-size: 0.82rem; }

.ov-bars { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.55rem; }
.ov-bars__row { display: flex; justify-content: space-between; gap: 0.5rem; font-size: 0.86rem; margin-bottom: 0.2rem; }
.ov-bars__track { height: 0.42rem; border-radius: 999px; background: var(--bg-alt); overflow: hidden; }
.ov-bars__track i { display: block; height: 100%; border-radius: 999px; background: linear-gradient(90deg, var(--brand-hi), var(--accent)); }
.ov-empty { font-size: 0.85rem; }

.ov-ops {
  display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.65rem 1rem;
  padding-top: 0.75rem; border-top: 1px solid var(--line); font-size: 0.88rem;
}
.ov-ops > span { display: inline-flex; align-items: center; gap: 0.4rem; flex-wrap: wrap; }
.ov-ops__links { display: flex; flex-wrap: wrap; gap: 0.5rem 1.25rem; font-weight: 500; }

.dates { display: flex; flex-wrap: wrap; gap: 0.65rem 1rem; font-size: 0.85rem; color: var(--muted); }
.dates label { display: inline-flex; align-items: center; gap: 0.4rem; }
.dinput { font: inherit; color: var(--text); background: var(--bg); border: 1px solid var(--line); border-radius: 6px; padding: 0.28rem 0.5rem; }
.dl-btn {
  display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.85rem; font-weight: 500;
  padding: 0.38rem 0.75rem; border: 1px solid color-mix(in srgb, var(--text) 22%, var(--line)); border-radius: 6px;
  background: color-mix(in srgb, var(--bg-alt) 58%, var(--surface)); color: var(--text); text-decoration: none;
  box-shadow: 0 1px 2px rgb(25 20 12 / 0.08); transition: background-color 0.14s ease, border-color 0.14s ease, transform 0.08s ease;
}
.dl-btn:hover { background: color-mix(in srgb, var(--brand) 12%, var(--surface)); border-color: color-mix(in srgb, var(--brand) 55%, var(--line)); }
.dl-btn:active { transform: translateY(1px); }
.sched-box { display: grid; gap: 0.65rem; padding: 0.85rem; border: 1px solid var(--line); border-radius: 6px; background: var(--bg); min-width: 0; }
.hour-field { max-width: 12rem; }
</style>
