<script setup lang="ts">
import { useToast } from 'primevue/usetoast'
import type { AdminEmailSettings } from '~/types/admin'

// Email: is sending working, who receives which email, the sender name, a test email per list,
// and where mail sent to the site address (lienhe@) is forwarded, with the spam controls.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })
useHead({ title: 'Email · The Fit' })

const api = useAdminApi()
const toast = useToast()

const data = ref<AdminEmailSettings>()
const form = ref({ senderName: '', notifyEmails: [] as string[], alertEmails: [] as string[], forwardEmails: [] as string[], blockedSenders: [] as string[], inboundDailyLimit: 50 })
const saved = ref('')
const saving = ref(false)

function fill(d: AdminEmailSettings) {
  data.value = d
  form.value = {
    senderName: d.senderName ?? '', notifyEmails: [...d.notifyEmails], alertEmails: [...d.alertEmails],
    forwardEmails: [...d.forwardEmails], blockedSenders: [...d.blockedSenders], inboundDailyLimit: d.inboundDailyLimit,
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
const fallbackHint = (fallback: string | null) => fallback
  ? `Chưa thêm email nào nên đang gửi tới ${fallback} (mặc định của máy chủ).`
  : 'Chưa có email nào: thông báo chỉ hiện trong trang quản trị.'

// Forwarding: an empty list uses the "new customer" list, then the server default.
const forwardFallback = computed(() => {
  const d = data.value
  if (!d) return [] as string[]
  return form.value.notifyEmails.length ? form.value.notifyEmails : d.defaultNotify ? [d.defaultNotify] : []
})
const forwardTargets = computed(() => (form.value.forwardEmails.length ? form.value.forwardEmails : forwardFallback.value))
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

const lists: { key: 'notifyEmails' | 'alertEmails', group: Group, label: string, hint: string, fallback: 'defaultNotify' | 'defaultAlert' }[] = [
  { key: 'notifyEmails', group: 'owner', label: 'Khách mới hỏi tư vấn & đánh giá mới', hint: 'Gửi ngay khi khách gửi form trên trang web. Ví dụ email của anh Cương và chị Nguyên.', fallback: 'defaultNotify' },
  { key: 'alertEmails', group: 'developer', label: 'Báo lỗi & cảnh báo quan trọng', hint: 'Khách báo lỗi trang web, đăng nhập lạ, lỗi máy chủ. Thường là email của người phát triển.', fallback: 'defaultAlert' },
]

const inspector = useInspector()
inspector.value = {
  stats: [],
  selected: null,
  tips: [
    'Bấm "Gửi thử" sau khi đổi email để chắc chắn email đến nơi.',
    'Lần đầu, email có thể vào thư mục Spam: mở và đánh dấu "Không phải spam" để các email sau vào Hộp thư đến.',
    'Báo cáo tuần / tháng cài riêng ở trang Báo cáo & Xuất file.',
    'Email khách gửi tới địa chỉ của phòng tập được chuyển tiếp về email riêng của anh: bấm Trả lời là trả lời thẳng cho khách.',
  ],
}
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Email</h1>
        <p class="muted">Ai nhận email từ trang web, và gửi thử để chắc chắn email đến nơi.</p>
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
        <strong>Email chưa được cài</strong>, nên trang web chưa gửi được thông báo khi có khách mới và chưa gửi báo cáo tuần / tháng.
        Mọi yêu cầu của khách vẫn nằm trong Hộp thư, không bị mất. Việc cài chỉ cần người phát triển làm một lần (khoảng 10 phút).
        Bạn vẫn có thể lưu danh sách email bên dưới ngay bây giờ.
        <details class="tech">
          <summary>Chi tiết kỹ thuật (cho người phát triển)</summary>
          Trang web gửi email qua <a href="https://resend.com" target="_blank" rel="noopener">Resend</a> (miễn phí 3.000 email/tháng), vì gói Hobby của Railway chặn SMTP.
          Xác minh tên miền <code>thefit.com.vn</code> trong Resend (thêm bản ghi DNS ở Cloudflare), tạo API key, rồi đặt cho service <code>api</code> trên Railway:
          <code>Mail__ResendApiKey</code>, <code>Mail__From</code> (ví dụ <code>The Fit &lt;lienhe@thefit.com.vn&gt;</code>), và nếu muốn <code>Mail__To</code>, <code>Mail__DevTo</code> làm email nhận mặc định.
        </details>
      </PMessage>
    </section>

    <section v-if="data" class="panel">
      <h2><Icon name="ph:users-three-duotone" /> Ai nhận email</h2>

      <AdminField label="Tên người gửi" :hint="`Tên hiện trong hộp thư người nhận. Địa chỉ gửi (${data.senderAddress}) cố định vì đã xác minh với nhà cung cấp email.`">
        <PInputText v-model="form.senderName" :placeholder="data.defaultSenderName ?? 'The Fit'" maxlength="60" class="name-input" />
      </AdminField>

      <div v-for="l in lists" :key="l.key" class="group">
        <AdminField :label="l.label" :hint="form[l.key].length ? l.hint : `${l.hint} ${fallbackHint(data[l.fallback])}`">
          <AdminEmailList v-model="form[l.key]" />
        </AdminField>
        <div class="group__test">
          <PButton label="Gửi thử" size="small" severity="secondary" outlined :disabled="!data.provider" :loading="testing === l.group" @click="sendTest(l.group)">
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
    <section v-if="data" class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:tray-arrow-down-duotone" /> Email khách gửi tới {{ data.senderAddress }}</h2>
        <span class="chip" :class="inboundState.tone"><Icon :name="inboundState.icon" /> {{ inboundState.text }}</span>
      </div>

      <template v-if="data.inboundReady">
        <p>
          Email gửi tới <strong>{{ data.senderAddress }}</strong> được chuyển tiếp tới
          <strong>{{ forwardTargets.length ? forwardTargets.join(', ') : '(chưa có ai)' }}</strong>.
          Bấm <em>Trả lời</em> trong email đó là trả lời thẳng cho khách (thư trả lời đi từ email của anh, ví dụ Gmail).
        </p>
        <p class="muted">
          Tháng này đã chuyển tiếp {{ data.forwardedThisMonth }} email<template v-if="data.lastInboundAt">, email gần nhất nhận {{ ago(data.lastInboundAt) }}</template>.
          Muốn thử: dùng email cá nhân gửi một email tới {{ data.senderAddress }}, vài giây sau nó đến hộp thư của anh.
        </p>
      </template>
      <PMessage v-else severity="warn" :closable="false">
        <strong>Chưa nhận được email gửi tới {{ data.senderAddress }}.</strong> Người phát triển cần cài một lần (khoảng 10 phút).
        Bạn vẫn có thể chọn người nhận và danh sách chặn bên dưới ngay bây giờ.
        <details class="tech">
          <summary>Chi tiết kỹ thuật (cho người phát triển)</summary>
          Trong Resend: Domains → thefit.com.vn → bật <em>Receiving</em> và thêm bản ghi MX nó đưa vào Cloudflare (xoá MX cũ của iNET).
          Webhooks → Add webhook: <code>https://www.thefit.com.vn/api/public/inbound-email</code>, sự kiện <code>email.received</code>.
          Chép <em>Signing secret</em> vào biến <code>Mail__ResendWebhookSecret</code> của service <code>api</code> trên Railway.
          <code>Mail__ResendApiKey</code> cần loại <em>Full access</em> để đọc được email nhận.
        </details>
      </PMessage>

      <AdminField
        label="Chuyển tiếp tới"
        :hint="form.forwardEmails.length
          ? 'Mỗi email khách gửi tới sẽ được gửi tới tất cả các địa chỉ này.'
          : `Để trống thì dùng danh sách &quot;Khách mới hỏi tư vấn&quot; ở trên${forwardFallback.length ? ` (${forwardFallback.join(', ')})` : ''}.`"
      >
        <AdminEmailList v-model="form.forwardEmails" />
      </AdminField>

      <div class="group">
        <AdminField label="Chặn người gửi" hint="Email từ những địa chỉ này không được chuyển tiếp. Ghi cả tên miền (@spam.com) để chặn mọi địa chỉ của nơi đó. Cũng có thể bấm &quot;Chặn người gửi&quot; ngay trong Hộp thư → Email.">
          <AdminEmailList v-model="form.blockedSenders" allow-domain placeholder="ten@spam.com hoặc @spam.com" />
        </AdminField>
      </div>

      <div class="group">
        <AdminField label="Giới hạn mỗi ngày" hint="Quá số này trong một ngày, email vẫn được giữ lại trong Hộp thư → Email nhưng không chuyển tiếp nữa. Chống bị spam dồn dập làm hết lượt gửi email miễn phí.">
          <PInputNumber v-model="form.inboundDailyLimit" :min="1" :max="500" show-buttons suffix=" email" class="limit-input" />
        </AdminField>
      </div>

      <PMessage severity="secondary" :closable="false" size="small">
        Tự động chặn: email giả mạo (không qua kiểm tra SPF, DKIM, DMARC), thư trả lời tự động, và người gửi quá 5 email trong 1 giờ.
        Email bị giữ lại hoặc bị chặn vẫn xem được ở <NuxtLink to="/admin/hop-thu?tab=email">Hộp thư → Email</NuxtLink>, và chuyển tiếp được nếu chặn nhầm.
      </PMessage>

      <div class="page__actions">
        <PButton label="Lưu" :loading="saving" :disabled="!dirty" @click="save"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
      </div>
    </section>
  </div>
</template>

<style scoped>
.name-input { width: min(28rem, 100%); }
.limit-input { width: 11rem; }
.group { display: grid; gap: 0.5rem; padding-top: 0.85rem; border-top: 1px solid var(--line); }
.group__test { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 0.75rem; }
.tech { margin-top: 0.5rem; font-size: 0.82rem; }
.tech summary { cursor: pointer; }
</style>
