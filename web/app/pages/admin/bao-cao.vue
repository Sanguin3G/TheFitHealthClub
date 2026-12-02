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
const newEmail = ref('')
const saving = ref(false)
const sending = ref<'weekly' | 'monthly' | null>(null)
const exportFrom = ref('')
const exportTo = ref('')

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

function addRecipient() {
  if (!settings.value) return
  const email = newEmail.value.trim()
  if (!email) return
  if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
    toast.add({ severity: 'warn', summary: 'Email chưa đúng dạng', detail: 'Ví dụ: ten@gmail.com', life: 4000 })
    return
  }
  if (!settings.value.recipients.some(r => r.toLowerCase() === email.toLowerCase())) {
    settings.value.recipients.push(email)
  }
  newEmail.value = ''
}

function removeRecipient(idx: number) {
  settings.value?.recipients.splice(idx, 1)
}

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
        <p class="muted">{{ preview.periodLabel }}</p>
        <ul class="totals">
          <li><strong>{{ preview.pageViews }}</strong> lượt xem trang (kỳ trước {{ preview.previousPageViews }}) · <strong>{{ preview.contactClicks }}</strong> lần bấm liên hệ</li>
          <li><strong>{{ preview.totalEnquiries }}</strong> yêu cầu tư vấn ({{ deltaText }})</li>
          <li><strong>{{ preview.joinedEnquiries }}</strong> đã đăng ký tập</li>
          <li><strong>{{ preview.totalReviewsInPeriod }}</strong> đánh giá mới<template v-if="preview.averageReviewRating"> ({{ preview.averageReviewRating }}★)</template></li>
          <li><strong>{{ preview.spamBlockedInPeriod }}</strong> tin rác đã chặn</li>
          <li><strong>{{ preview.contentCompletionPercent }}%</strong> nội dung đã kiểm tra</li>
        </ul>

        <table class="list">
          <tbody>
            <tr>
              <td><strong>Trạng thái tư vấn</strong></td>
              <td>Mới: {{ preview.newEnquiries }} · Đã liên hệ: {{ preview.contactedEnquiries }} · Đã đăng ký tập: {{ preview.joinedEnquiries }} · Đóng: {{ preview.closedEnquiries }}</td>
            </tr>
            <tr>
              <td><strong>Ngôn ngữ khách hỏi</strong></td>
              <td>Tiếng Việt: {{ preview.enquiriesByLanguage.vi ?? 0 }} · English: {{ preview.enquiriesByLanguage.en ?? 0 }} · 中文: {{ preview.enquiriesByLanguage.zh ?? 0 }}</td>
            </tr>
            <tr v-if="preview.topPages.length">
              <th>Trang xem nhiều</th>
              <td>{{ preview.topPages.map(t => `${t.name} (${t.count})`).join(' · ') }}</td>
            </tr>
            <tr v-if="preview.clicksByChannel.length">
              <th>Khách bấm liên hệ qua</th>
              <td>{{ preview.clicksByChannel.map(t => `${t.name} (${t.count})`).join(' · ') }}</td>
            </tr>
            <tr v-if="preview.topTopics.length">
              <td><strong>Gói được hỏi nhiều</strong></td>
              <td>{{ preview.topTopics.map(t => `${t.name} (${t.count})`).join(' · ') }}</td>
            </tr>
            <tr>
              <td><strong>Lịch tập & đánh giá chờ duyệt</strong></td>
              <td>{{ preview.activeWeeklySlots }} lớp/tuần · 14 ngày tới có {{ preview.upcomingChanges }} thay đổi, {{ preview.upcomingClosures }} ngày nghỉ · {{ preview.pendingReviews }} đánh giá chờ duyệt</td>
            </tr>
          </tbody>
        </table>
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
        <strong>Email chưa được cài</strong>, nên trang web chưa gửi được thông báo khi có khách mới và chưa gửi báo cáo tuần / tháng.
        Mọi yêu cầu của khách vẫn nằm trong Hộp thư, không bị mất. Việc cài chỉ cần người phát triển làm một lần (khoảng 10 phút).
        Bạn vẫn có thể lưu danh sách email nhận báo cáo ngay bây giờ.
        <details class="tech">
          <summary>Chi tiết kỹ thuật (cho người phát triển)</summary>
          Trang web gửi email qua <a href="https://resend.com" target="_blank" rel="noopener">Resend</a> (miễn phí 3.000 email/tháng), vì gói Hobby của Railway chặn SMTP.
          Xác minh tên miền <code>thefit.com.vn</code> trong Resend (thêm bản ghi DNS ở Cloudflare), tạo API key, rồi đặt cho service <code>api</code> trên Railway:
          <code>Mail__ResendApiKey</code>, <code>Mail__From</code> (ví dụ <code>The Fit &lt;lienhe@thefit.com.vn&gt;</code>), <code>Mail__To</code> (chủ phòng tập) và <code>Mail__DevTo</code> (người phát triển).
        </details>
      </PMessage>

      <AdminField label="Danh sách email nhận báo cáo" hint="Ví dụ email của anh Cương và chị Nguyên. Bấm Thêm sau mỗi địa chỉ.">
        <div class="rec-add">
          <PInputText v-model="newEmail" type="email" placeholder="nhap-email@gmail.com" fluid @keydown.enter.prevent="addRecipient" />
          <PButton label="Thêm" severity="secondary" outlined type="button" @click="addRecipient"><template #icon><Icon name="ph:plus" /></template></PButton>
        </div>
        <div v-if="settings.recipients.length" class="chips">
          <span v-for="(email, idx) in settings.recipients" :key="email" class="chip">
            {{ email }}
            <button type="button" class="chip__x" :aria-label="`Bỏ ${email}`" @click="removeRecipient(idx)"><Icon name="ph:x" /></button>
          </span>
        </div>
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
.dates { display: flex; flex-wrap: wrap; gap: 0.65rem 1rem; font-size: 0.85rem; color: var(--muted); }
.dates label { display: inline-flex; align-items: center; gap: 0.4rem; }
.dinput { font: inherit; color: var(--text); background: var(--bg); border: 1px solid var(--line); border-radius: 6px; padding: 0.28rem 0.5rem; }
.dl-btn {
  display: inline-flex; align-items: center; gap: 0.35rem; font-size: 0.85rem;
  padding: 0.35rem 0.7rem; border: 1px solid var(--line); border-radius: 6px;
  background: var(--bg); color: var(--text); text-decoration: none;
}
.dl-btn:hover { border-color: var(--accent); }
.rec-add { display: flex; gap: 0.5rem; align-items: center; max-width: 28rem; }
.chips { display: flex; flex-wrap: wrap; gap: 0.4rem; margin-top: 0.5rem; }
.chip__x { background: none; border: 0; padding: 0; margin-left: 0.2rem; cursor: pointer; color: inherit; display: inline-flex; align-items: center; }
.sched-box { display: grid; gap: 0.65rem; padding: 0.85rem; border: 1px solid var(--line); border-radius: 6px; background: var(--bg); }
.hour-field { max-width: 12rem; }
.tech { margin-top: 0.5rem; font-size: 0.82rem; }
.tech summary { cursor: pointer; }
</style>
