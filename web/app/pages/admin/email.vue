<script setup lang="ts">
import { useToast } from 'primevue/usetoast'
import type { AdminEmailSettings } from '~/types/admin'

// Email: is sending working, who receives which email, the sender name, and a test email per list.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })
useHead({ title: 'Email · The Fit' })

const api = useAdminApi()
const toast = useToast()

const data = ref<AdminEmailSettings>()
const form = ref({ senderName: '', notifyEmails: [] as string[], alertEmails: [] as string[] })
const saved = ref('')
const saving = ref(false)

function fill(d: AdminEmailSettings) {
  data.value = d
  form.value = { senderName: d.senderName ?? '', notifyEmails: [...d.notifyEmails], alertEmails: [...d.alertEmails] }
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
  </div>
</template>

<style scoped>
.name-input { width: min(28rem, 100%); }
.group { display: grid; gap: 0.5rem; padding-top: 0.85rem; border-top: 1px solid var(--line); }
.group__test { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem 0.75rem; }
.tech { margin-top: 0.5rem; font-size: 0.82rem; }
.tech summary { cursor: pointer; }
</style>
