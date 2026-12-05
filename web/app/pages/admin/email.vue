<script setup lang="ts">
import { useToast } from 'primevue/usetoast'
import type { AdminEmailSettings, EnquiryEmailMode } from '~/types/admin'

// Email: who receives which email, sender name, calm default rules (with an optional "Tùy chỉnh thêm" toggle),
// test emails, and forwarding for mail sent to lienhe@.
// Empty lists genuinely mean nobody (no hidden server fallbacks after initial startup bootstrap).
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })
useHead({ title: 'Email · The Fit' })

const api = useAdminApi()
const toast = useToast()

const DEFAULTS = {
  enquiryEmailMode: 'Immediate' as EnquiryEmailMode,
  quietHoursEnabled: true,
  quietStartHour: 21,
  quietEndHour: 7,
  enquiryDailyInstantCap: 5,
  reviewReminderEnabled: true,
  reviewMinCount: 5,
  reviewWaitDays: 7,
  reviewCooldownDays: 7,
  devAlertCooldownHours: 6,
  securityNotifyOwner: true,
  securityNotifyDeveloper: true,
}

const data = ref<AdminEmailSettings>()
const form = ref({
  senderName: '',
  notifyEmails: [] as string[],
  alertEmails: [] as string[],
  forwardEmails: [] as string[],
  blockedSenders: [] as string[],
  inboundDailyLimit: 50,
  ...DEFAULTS,
})
const saved = ref('')
const saving = ref(false)
const showCustomRules = ref(false)
const showInboundProtection = ref(false)

function fill(d: AdminEmailSettings) {
  data.value = d
  form.value = {
    senderName: d.senderName ?? '',
    notifyEmails: [...d.notifyEmails],
    alertEmails: [...d.alertEmails],
    forwardEmails: [...d.forwardEmails],
    blockedSenders: [...d.blockedSenders],
    inboundDailyLimit: d.inboundDailyLimit,
    enquiryEmailMode: d.enquiryEmailMode,
    quietHoursEnabled: d.quietHoursEnabled,
    quietStartHour: d.quietStartHour,
    quietEndHour: d.quietEndHour,
    enquiryDailyInstantCap: d.enquiryDailyInstantCap,
    reviewReminderEnabled: d.reviewReminderEnabled,
    reviewMinCount: d.reviewMinCount,
    reviewWaitDays: d.reviewWaitDays,
    reviewCooldownDays: d.reviewCooldownDays,
    devAlertCooldownHours: d.devAlertCooldownHours,
    securityNotifyOwner: d.securityNotifyOwner,
    securityNotifyDeveloper: d.securityNotifyDeveloper,
  }
  saved.value = JSON.stringify(form.value)
}
onMounted(async () => fill(await api.get<AdminEmailSettings>('email')))
const dirty = computed(() => !!data.value && JSON.stringify(form.value) !== saved.value)

async function save() {
  saving.value = true
  try {
    fill(await api.put<AdminEmailSettings>('email', form.value))
    toast.add({ severity: 'success', summary: 'Đã lưu cài đặt email', life: 2500 })
    return true
  }
  catch { return false }
  finally { saving.value = false }
}

function resetRuleDefaults() {
  Object.assign(form.value, DEFAULTS)
  toast.add({ severity: 'info', summary: 'Đã đặt lại theo mặc định gợi ý', detail: 'Bấm Lưu để áp dụng.', life: 3000 })
}

// Test email: saves first if needed, then shows the real result under the list (e.g. why the provider refused).
type Group = 'owner' | 'developer'
const testing = ref<Group | null>(null)
const result = ref<{ group: Group, ok: boolean, text: string } | null>(null)
async function sendTest(group: Group) {
  result.value = null
  if (dirty.value && !(await save())) return
  testing.value = group
  try {
    const res = await api.post<{ to: string[] }>('email/test', { group }, true)
    result.value = { group, ok: true, text: `Đã gửi tới ${res.to.join(', ')}. Mở hộp thư để kiểm tra; nếu không thấy, xem thư mục Spam / Quảng cáo.` }
  }
  catch (e) {
    const x = explain(e)
    result.value = { group, ok: false, text: (e as { statusCode?: number }).statusCode === 400 ? x.detail.replace(/^Email thử: /, '') : `${x.title}. ${x.detail}` }
  }
  finally { testing.value = null }
}

const sender = computed(() => {
  const d = data.value
  if (!d) return ''
  const name = form.value.senderName.trim() || d.defaultSenderName
  return name ? `${name} <${d.senderAddress}>` : d.senderAddress
})
const padHour = (h: number) => `${String(h).padStart(2, '0')}:00`

const enquirySummary = computed(() => {
  const f = form.value
  if (f.enquiryEmailMode === 'Off') return 'Tắt (xem trực tiếp trong Hộp thư).'
  if (f.enquiryEmailMode === 'DailyDigest') return `Gom 1 email tổng hợp lúc ${padHour(f.quietEndHour)} mỗi sáng.`
  const night = f.quietHoursEnabled ? `đêm ${padHour(f.quietStartHour)}–${padHour(f.quietEndHour)} giữ lại gửi gộp lúc ${padHour(f.quietEndHour)}` : 'gửi cả ban đêm'
  return `Gửi ngay ban ngày (tối đa ${f.enquiryDailyInstantCap} email/ngày), ${night}.`
})
const reviewSummary = computed(() => {
  const f = form.value
  if (!f.reviewReminderEnabled) return 'Tắt (xem số đánh giá chờ ở thanh bên).'
  return `Không gửi từng cái; chỉ nhắc khi ≥ ${f.reviewMinCount} đánh giá chờ hoặc chờ ≥ ${f.reviewWaitDays} ngày (tối đa 1 email / ${f.reviewCooldownDays} ngày).`
})
const devSummary = computed(() => {
  const h = form.value.devAlertCooldownHours
  return h <= 0 ? 'Gửi ngay mỗi lần có lỗi.' : `Gửi ngay lần đầu, sau đó tối đa 1 email / ${h} giờ mỗi loại lỗi.`
})
const securitySummary = computed(() => {
  const f = form.value
  const who = [f.securityNotifyOwner && 'chủ phòng tập', f.securityNotifyDeveloper && 'người phát triển'].filter(Boolean)
  return who.length ? `Gửi ngay cho ${who.join(' và ')} khi khóa tài khoản, sai 2FA, tắt 2 bước hoặc đặt lại mật khẩu.` : 'Không gửi email (chỉ hiện trong Thông báo).'
})

const inboundState = computed(() => {
  const d = data.value
  if (!d?.inboundReady) return { tone: 'chip--warn', icon: 'ph:warning', text: 'Chưa cài' }
  if (!d.lastInboundAt) return { tone: '', icon: 'ph:hourglass', text: 'Chưa nhận email nào' }
  return { tone: 'chip--good', icon: 'ph:check-circle', text: 'Đang hoạt động' }
})
const ago = (iso: string) => {
  const h = (Date.now() - new Date(iso).getTime()) / 3_600_000
  return h < 1 ? 'vừa xong' : h < 24 ? `${Math.floor(h)} giờ trước` : `${Math.floor(h / 24)} ngày trước`
}

const lists: { key: 'notifyEmails' | 'alertEmails', group: Group, label: string, hint: string }[] = [
  { key: 'notifyEmails', group: 'owner', label: 'Khách hỏi tư vấn & nhắc duyệt đánh giá', hint: 'Ví dụ email của anh Cương và chị Nguyên.' },
  { key: 'alertEmails', group: 'developer', label: 'Báo lỗi & cảnh báo kỹ thuật', hint: 'Khách báo lỗi trang web, lỗi chuyển tiếp, lỗi máy chủ. Thường là email của người phát triển.' },
]

const modeOptions: { value: EnquiryEmailMode, label: string }[] = [
  { value: 'Immediate', label: 'Gửi ngay ban ngày (khuyên dùng)' },
  { value: 'DailyDigest', label: 'Gom 1 email mỗi sáng' },
  { value: 'Off', label: 'Không gửi email' },
]

const inspector = useInspector()
inspector.value = {
  stats: [],
  selected: null,
  tips: [
    'Để trống danh sách = không ai nhận email đó (thông tin vẫn hiện đầy đủ trong trang quản trị).',
    'Mặc định đã được chỉnh gọn để tránh làm phiền ban đêm hoặc gửi dồn dập khi có đánh giá mới.',
    'Lần đầu, email có thể vào thư mục Spam: mở và đánh dấu "Không phải spam".',
    'Báo cáo tuần / tháng cài riêng ở trang Báo cáo & Xuất file.',
  ],
}
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Email</h1>
        <p class="muted">Ai nhận email từ trang web, quy tắc tránh làm phiền, và gửi thử để chắc chắn email đến nơi.</p>
      </div>
    </header>

    <section v-if="data" class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:paper-plane-tilt-duotone" /> Gửi email</h2>
        <span class="chip" :class="data.provider ? 'chip--good' : 'chip--warn'">
          <Icon :name="data.provider ? 'ph:check-circle' : 'ph:warning'" /> {{ data.provider ? 'Đang hoạt động' : 'Chưa cài' }}
        </span>
      </div>
      <p v-if="data.provider">
        Email gửi từ <strong>{{ sender }}</strong>{{ data.provider === 'resend' ? ' qua Resend' : '' }}.
      </p>
      <PMessage v-else severity="warn" :closable="false">
        <strong>Email chưa được cài</strong>, nên trang web chưa gửi được thông báo và báo cáo tuần / tháng.
        Mọi yêu cầu của khách vẫn nằm trong Hộp thư, không bị mất. Việc cài chỉ cần người phát triển làm một lần (khoảng 10 phút).
        Bạn vẫn có thể lưu danh sách email và quy tắc bên dưới ngay bây giờ.
        <details class="tech">
          <summary>Chi tiết kỹ thuật (cho người phát triển)</summary>
          Trang web gửi email qua <a href="https://resend.com" target="_blank" rel="noopener">Resend</a> (miễn phí 3.000 email/tháng), vì gói Hobby của Railway chặn SMTP.
          Xác minh tên miền <code>thefit.com.vn</code> trong Resend (thêm bản ghi DNS ở Cloudflare), tạo API key, rồi đặt cho service <code>api</code> trên Railway:
          <code>Mail__ResendApiKey</code>, <code>Mail__From</code> (ví dụ <code>The Fit &lt;lienhe@thefit.com.vn&gt;</code>), và nếu muốn <code>Mail__To</code>, <code>Mail__DevTo</code> làm gợi ý ban đầu.
        </details>
      </PMessage>
    </section>

    <section v-if="data" class="panel">
      <h2><Icon name="ph:users-three-duotone" /> Ai nhận email</h2>

      <AdminField label="Tên người gửi" :hint="`Tên hiện trong hộp thư người nhận. Địa chỉ gửi (${data.senderAddress}) cố định vì đã xác minh với nhà cung cấp email.`">
        <PInputText v-model="form.senderName" :placeholder="data.defaultSenderName ?? 'The Fit'" maxlength="60" class="name-input" />
      </AdminField>

      <div v-for="l in lists" :key="l.key" class="group">
        <AdminField
          :label="l.label"
          :hint="form[l.key].length ? l.hint : `${l.hint} Hiện để trống: không ai nhận email này — thông tin vẫn hiện đầy đủ trong trang quản trị.`"
        >
          <AdminEmailList v-model="form[l.key]" />
        </AdminField>
        <div class="group__test">
          <PButton label="Gửi thử" size="small" severity="secondary" outlined :disabled="!data.provider || !form[l.key].length" :loading="testing === l.group" @click="sendTest(l.group)">
            <template #icon><Icon name="ph:paper-plane-tilt" /></template>
          </PButton>
          <PMessage v-if="result?.group === l.group" :severity="result.ok ? 'success' : 'error'" size="small" :closable="false">{{ result.text }}</PMessage>
        </div>
      </div>

      <p class="muted">Báo cáo tuần / tháng: chọn người nhận ở <NuxtLink to="/admin/bao-cao">Báo cáo & Xuất file</NuxtLink>.</p>

      <div class="page__actions">
        <PButton label="Lưu" :loading="saving" :disabled="!dirty" @click="save"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
      </div>
    </section>

    <!-- Notification frequency & quiet-hours rules -->
    <section v-if="data" class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:bell-slash-duotone" /> Quy tắc gửi email (tránh làm phiền)</h2>
        <PButton
          :label="showCustomRules ? 'Thu gọn' : 'Tùy chỉnh thêm'"
          size="small"
          severity="secondary"
          outlined
          @click="showCustomRules = !showCustomRules"
        >
          <template #icon><Icon :name="showCustomRules ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
        </PButton>
      </div>

      <p class="muted">Mặc định đã bật sẵn để không gửi email ban đêm, không gửi lặt vặt mỗi đánh giá hay lặp lỗi kỹ thuật.</p>

      <ul class="summary-list">
        <li><Icon name="ph:chat-circle-text-duotone" /> <div><strong>Khách hỏi tư vấn:</strong> {{ enquirySummary }}</div></li>
        <li><Icon name="ph:star-duotone" /> <div><strong>Đánh giá chờ duyệt:</strong> {{ reviewSummary }}</div></li>
        <li><Icon name="ph:bug-beetle-duotone" /> <div><strong>Báo lỗi & sự cố kỹ thuật:</strong> {{ devSummary }}</div></li>
        <li><Icon name="ph:shield-warning-duotone" /> <div><strong>Bảo mật tài khoản:</strong> {{ securitySummary }}</div></li>
      </ul>

      <div v-if="showCustomRules" class="adv-body">
        <div class="rule-block">
          <h3><Icon name="ph:chat-circle-text-duotone" /> Khách hỏi tư vấn</h3>
          <div class="form-grid form-grid--2">
            <AdminField label="Cách gửi email">
              <PSelect v-model="form.enquiryEmailMode" :options="modeOptions" option-label="label" option-value="value" fluid />
            </AdminField>
            <AdminField v-if="form.enquiryEmailMode === 'Immediate'" label="Tối đa email gửi ngay / ngày" hint="Từ khách tiếp theo trong ngày sẽ gom vào email sáng hôm sau.">
              <PInputNumber v-model="form.enquiryDailyInstantCap" :min="1" :max="100" show-buttons fluid />
            </AdminField>
          </div>
          <label v-if="form.enquiryEmailMode !== 'Off'" class="flag-row">
            <PToggleSwitch v-model="form.quietHoursEnabled" /> Giữ email ban đêm để gom gửi 1 lần buổi sáng (giờ Việt Nam)
          </label>
          <div v-if="form.enquiryEmailMode !== 'Off' && form.quietHoursEnabled" class="form-grid form-grid--2">
            <AdminField label="Giờ bắt đầu nghỉ đêm (0–23)">
              <PInputNumber v-model="form.quietStartHour" :min="0" :max="23" show-buttons suffix=":00" fluid />
            </AdminField>
            <AdminField label="Giờ gửi gộp buổi sáng (0–23)">
              <PInputNumber v-model="form.quietEndHour" :min="0" :max="23" show-buttons suffix=":00" fluid />
            </AdminField>
          </div>
        </div>

        <div class="rule-block">
          <h3><Icon name="ph:star-duotone" /> Đánh giá chờ duyệt</h3>
          <label class="flag-row">
            <PToggleSwitch v-model="form.reviewReminderEnabled" /> Gửi email nhắc khi có đánh giá chờ duyệt lâu hoặc nhiều
          </label>
          <div v-if="form.reviewReminderEnabled" class="form-grid form-grid--3">
            <AdminField label="Khi số đánh giá chờ ≥">
              <PInputNumber v-model="form.reviewMinCount" :min="1" :max="100" show-buttons fluid />
            </AdminField>
            <AdminField label="Hoặc chờ lâu ≥ (ngày)">
              <PInputNumber v-model="form.reviewWaitDays" :min="1" :max="90" show-buttons suffix=" ngày" fluid />
            </AdminField>
            <AdminField label="Khoảng cách tối thiểu giữa 2 lần nhắc">
              <PInputNumber v-model="form.reviewCooldownDays" :min="1" :max="90" show-buttons suffix=" ngày" fluid />
            </AdminField>
          </div>
        </div>

        <div class="rule-block">
          <h3><Icon name="ph:bug-beetle-duotone" /> Báo lỗi & cảnh báo kỹ thuật</h3>
          <AdminField label="Giãn cách giữa 2 email cùng loại lỗi (giờ)" hint="Đặt 0 để gửi ngay mọi lần.">
            <PInputNumber v-model="form.devAlertCooldownHours" :min="0" :max="168" show-buttons suffix=" giờ" fluid class="limit-input" />
          </AdminField>
        </div>

        <div class="rule-block">
          <h3><Icon name="ph:shield-warning-duotone" /> Bảo mật tài khoản (khóa mật khẩu, sai 2FA, tắt 2 bước, đặt lại khẩn cấp)</h3>
          <p class="muted">Cài đặt người nhận email khẩn cấp và ngưỡng cảnh báo chống spam đã được chuyển gọn sang trang <NuxtLink to="/admin/bao-mat">Bảo mật →</NuxtLink></p>
        </div>

        <div class="page__actions">
          <PButton label="Lưu" :loading="saving" :disabled="!dirty" @click="save"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
          <PButton label="Khôi phục mặc định" severity="secondary" outlined @click="resetRuleDefaults"><template #icon><Icon name="ph:arrow-counter-clockwise" /></template></PButton>
        </div>
      </div>
    </section>

    <section v-if="data" class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:tray-arrow-down-duotone" /> Email khách gửi tới {{ data.senderAddress }}</h2>
        <span class="chip" :class="inboundState.tone"><Icon :name="inboundState.icon" /> {{ inboundState.text }}</span>
      </div>

      <template v-if="data.inboundReady">
        <PMessage v-if="!form.forwardEmails.length" severity="warn" :closable="false">
          <strong>Chưa có email nhận chuyển tiếp.</strong> Email gửi tới {{ data.senderAddress }} vẫn được giữ trong <NuxtLink to="/admin/hop-thu?tab=email">Hộp thư → Email</NuxtLink> nhưng chưa tự động chuyển tiếp cho ai cho tới khi bạn thêm email bên dưới.
        </PMessage>
        <p v-else>
          Email gửi tới <strong>{{ data.senderAddress }}</strong> được chuyển tiếp tới
          <strong>{{ form.forwardEmails.join(', ') }}</strong>.
          Bấm <em>Trả lời</em> trong email đó là trả lời thẳng cho khách (thư trả lời đi từ email của anh, ví dụ Gmail).
        </p>
        <p class="muted">
          Tháng này đã chuyển tiếp {{ data.forwardedThisMonth }} email<template v-if="data.lastInboundAt">, email gần nhất nhận {{ ago(data.lastInboundAt) }}</template>.
        </p>
      </template>
      <PMessage v-else severity="warn" :closable="false">
        <strong>Chưa nhận được email gửi tới {{ data.senderAddress }}.</strong> Người phát triển cần cài một lần (khoảng 10 phút).
        Bạn vẫn có thể chọn người nhận và danh sách chặn bên dưới ngay bây giờ.
        <details class="tech">
          <summary>Chi tiết kỹ thuật (cho người phát triển)</summary>
          Trong Resend: Domains → thefit.com.vn → bật <em>Receiving</em> và thêm bản ghi MX nó đưa vào Cloudflare (xóa MX cũ của iNET).
          Webhooks → Add webhook: <code>https://www.thefit.com.vn/api/public/inbound-email</code>, sự kiện <code>email.received</code>.
          Chép <em>Signing secret</em> vào biến <code>Mail__ResendWebhookSecret</code> của service <code>api</code> trên Railway.
          <code>Mail__ResendApiKey</code> cần loại <em>Full access</em> để đọc được email nhận.
        </details>
      </PMessage>

      <AdminField
        label="Chuyển tiếp tới"
        :hint="form.forwardEmails.length
          ? 'Mỗi email khách gửi tới sẽ được gửi tới tất cả các địa chỉ này.'
          : 'Để trống thì không tự động chuyển tiếp (email vẫn giữ ở Hộp thư → Email để anh xem).'"
      >
        <AdminEmailList v-model="form.forwardEmails" />
      </AdminField>

      <div class="adv-section">
        <div class="adv-head">
          <h3><Icon name="ph:funnel-duotone" /> Bộ lọc spam & giới hạn chuyển tiếp</h3>
          <PButton
            :label="showInboundProtection ? 'Thu gọn' : 'Tùy chỉnh thêm'"
            size="small"
            severity="secondary"
            outlined
            @click="showInboundProtection = !showInboundProtection"
          >
            <template #icon><Icon :name="showInboundProtection ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
          </PButton>
        </div>

        <ul class="summary-list">
          <li>
            <Icon name="ph:shield-check-duotone" />
            <div>
              <strong>Đang bảo vệ:</strong>
              Chặn <strong>{{ form.blockedSenders.length }}</strong> địa chỉ/tên miền · Tối đa <strong>{{ form.inboundDailyLimit }} email/ngày</strong> · Tự động giữ thư giả mạo (SPF/DKIM/DMARC), thư tự động và gửi quá 5 email/giờ.
            </div>
          </li>
        </ul>

        <div v-if="showInboundProtection" class="adv-body">
          <AdminField label="Chặn người gửi" hint="Email từ những địa chỉ này không được chuyển tiếp. Ghi cả tên miền (@spam.com) để chặn mọi địa chỉ của nơi đó. Cũng có thể bấm &quot;Chặn người gửi&quot; ngay trong Hộp thư → Email.">
            <AdminEmailList v-model="form.blockedSenders" allow-domain placeholder="ten@spam.com hoặc @spam.com" />
          </AdminField>

          <AdminField label="Giới hạn mỗi ngày" hint="Quá số này trong một ngày, email vẫn được giữ lại trong Hộp thư → Email nhưng không chuyển tiếp nữa. Chống bị spam dồn dập làm hết lượt gửi email miễn phí.">
            <PInputNumber v-model="form.inboundDailyLimit" :min="1" :max="500" show-buttons suffix=" email" fluid class="limit-input" />
          </AdminField>

          <PMessage severity="secondary" :closable="false" size="small">
            Tự động chặn: email giả mạo (không qua kiểm tra SPF, DKIM, DMARC), thư trả lời tự động, và người gửi quá 5 email trong 1 giờ.
            Email bị giữ lại hoặc bị chặn vẫn xem được ở <NuxtLink to="/admin/hop-thu?tab=email">Hộp thư → Email</NuxtLink>, và chuyển tiếp được nếu chặn nhầm.
          </PMessage>
        </div>
      </div>

      <div class="page__actions">
        <PButton label="Lưu" :loading="saving" :disabled="!dirty" @click="save"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
      </div>
    </section>
  </div>
</template>

<style scoped>
.name-input { width: min(28rem, 100%); }
.limit-input { width: min(12rem, 100%); max-width: 12rem; }
.limit-input :deep(.p-inputnumber-input) { min-width: 0; }
.group { display: grid; gap: 0.5rem; padding-top: 0.85rem; border-top: 1px solid var(--line); }
.group__test { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 0.75rem; }
.tech { margin-top: 0.5rem; font-size: 0.82rem; }
.tech summary { cursor: pointer; }

.rule-block { display: grid; grid-template-columns: minmax(0, 1fr); gap: 0.65rem; min-width: 0; }
.rule-block + .rule-block { padding-top: 0.85rem; border-top: 1px dashed var(--line); }
.rule-block h3 { display: flex; align-items: center; gap: 0.45rem; font-size: 0.98rem; margin: 0; }
.rule-block :deep(.p-inputnumber),
.rule-block :deep(.p-inputnumber-input),
.rule-block :deep(.p-select) { min-width: 0; max-width: 100%; }
.flag-row { display: flex; align-items: flex-start; gap: 0.55rem; min-width: 0; }
.sec-flags { display: grid; gap: 0.45rem; }
.form-grid--3 { grid-template-columns: repeat(3, minmax(0, 1fr)); }
@media (max-width: 720px) { .form-grid--3 { grid-template-columns: minmax(0, 1fr); } }
</style>
