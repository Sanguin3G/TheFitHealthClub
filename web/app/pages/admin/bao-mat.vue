<script setup lang="ts">
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import type { AccountActivityEmails, AdminAccount, AdminRole, AdminSecurityOverview } from '~/types/admin'

// Security Hub (/admin/bao-mat): 7-day security status, multi-account roles (Owner/Developer/Staff),
// alert thresholds, and 90-day login/security activity log. Accessible to Owner & Developer.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })
useHead({ title: 'Bảo mật & Tài khoản · The Fit' })

const api = useAdminApi()
const confirm = useConfirm()
const toast = useToast()

const overview = ref<AdminSecurityOverview>()
const accounts = ref<AdminAccount[]>([])
const loading = ref(true)

const SECURITY_DEFAULTS = {
  wrongPasswordAlertThreshold: 3,
  rateLimitAlertThreshold: 20,
  securityNotifyOwner: true,
  securityNotifyDeveloper: true,
  accountActivityEmails: 'Developer' as AccountActivityEmails,
}

const settingsForm = ref({ ...SECURITY_DEFAULTS })
const showSecurityRules = ref(false)

const { dirty, mark } = useUnsaved(settingsForm, async () => {
  const saved = await api.put<AdminSecurityOverview['settings']>('security/settings', settingsForm.value)
  if (overview.value) overview.value.settings = saved
  toast.add({ severity: 'success', summary: 'Đã lưu quy tắc bảo mật', life: 2500 })
  void load() // the history below gains a line
  return { ...saved }
})

function resetSecurityDefaults() {
  Object.assign(settingsForm.value, SECURITY_DEFAULTS)
  toast.add({ severity: 'info', summary: 'Đã đặt lại theo mặc định gợi ý', detail: 'Bấm Lưu để áp dụng.', life: 3000 })
}

const activityOptions: { value: AccountActivityEmails, label: string }[] = [
  { value: 'Developer', label: 'Chỉ người phát triển (khuyên dùng)' },
  { value: 'SecurityList', label: 'Cùng người nhận email khẩn cấp' },
  { value: 'Off', label: 'Không gửi email' },
]
const activitySummary = computed(() => ({
  Developer: 'Email cho người phát triển.',
  SecurityList: 'Email cho cùng người nhận email khẩn cấp.',
  Off: 'Không gửi email.',
})[settingsForm.value.accountActivityEmails])

const securityWhoSummary = computed(() => {
  const who = [
    settingsForm.value.securityNotifyOwner && 'Chủ phòng tập',
    settingsForm.value.securityNotifyDeveloper && 'Người phát triển',
  ].filter(Boolean)
  return who.length ? who.join(' và ') : 'Không gửi email (chỉ hiện trong Thông báo)'
})

async function load() {
  loading.value = true
  try {
    const [ov, acc] = await Promise.all([
      api.get<AdminSecurityOverview>('security/overview'),
      api.get<AdminAccount[]>('security/accounts'),
    ])
    overview.value = ov
    // Also runs after an account change; rules being edited stay as they are.
    if (!dirty.value) {
      settingsForm.value = { ...ov.settings }
      mark()
    }
    accounts.value = acc
  }
  finally { loading.value = false }
}
onMounted(async () => {
  await load()
  // The báo cáo reminder links straight to the backup section; jump there once the page has its content.
  if (useRoute().hash === '#sao-luu') document.getElementById('sao-luu')?.scrollIntoView({ block: 'start' })
})

// ── Backup: one .zip with all data and photos, for the owner's Google Drive (no automatic backups on the hosting plan) ──
const BACKUP_REMIND_DAYS = 30
const backingUp = ref(false)
const backupDue = computed(() => {
  const at = overview.value?.lastBackupAt
  return !at || Date.now() - new Date(at).getTime() > BACKUP_REMIND_DAYS * 86_400_000
})

async function downloadBackup() {
  backingUp.value = true
  try {
    const blob = await $fetch<Blob>('/api/admin/security/backup', { responseType: 'blob' })
    const url = URL.createObjectURL(blob)
    const link = document.createElement('a')
    link.href = url
    link.download = `thefit-sao-luu-${new Date().toLocaleDateString('sv-SE')}.zip`
    link.click()
    setTimeout(() => URL.revokeObjectURL(url), 60_000)
    toast.add({ severity: 'success', summary: 'Đã tải bản sao lưu', detail: 'Hãy cất file vào Google Drive (thư mục riêng, không chia sẻ).', life: 6000 })
    await load()
  }
  catch (e) {
    if ((e as { statusCode?: number }).statusCode === 401) return navigateTo('/admin/login')
    const x = explain(e)
    toast.add({ severity: 'error', summary: 'Chưa tải được bản sao lưu', detail: `${x.title}. ${x.detail}${x.code ? ` (mã ${x.code})` : ''}`, life: 8000 })
  }
  finally { backingUp.value = false }
}

const roles: { value: AdminRole, label: string, hint: string }[] = [
  { value: 'Owner', label: 'Chủ phòng tập', hint: 'Toàn quyền mọi trang quản trị, bảo mật và tài khoản.' },
  { value: 'Developer', label: 'Người phát triển', hint: 'Toàn quyền kỹ thuật & nội dung; hiện rõ vai trò trong nhật ký bảo mật.' },
  { value: 'Staff', label: 'Quản lý nội dung', hint: 'Sửa nội dung, lịch tập, đánh giá, hộp thư & báo cáo. Không sửa Email, Bảo mật.' },
]
const roleLabel = (r: string) => roles.find(x => x.value === r)?.label ?? r
const roleHint = (r: AdminRole) => roles.find(x => x.value === r)?.hint ?? ''

// ── Add / Edit account dialog ──
const dialogOpen = ref(false)
const editing = ref<AdminAccount | null>(null)
const form = ref({ name: '', email: '', role: 'Developer' as AdminRole, password: '', unlock: false })
const accountBusy = ref(false)
const closeAccount = useDraft(computed({ get: () => (dialogOpen.value ? form.value : null), set: (v) => { if (!v) dialogOpen.value = false } }))

function openAdd() {
  editing.value = null
  form.value = { name: '', email: '', role: 'Developer', password: '', unlock: false }
  dialogOpen.value = true
}

function openEdit(a: AdminAccount) {
  editing.value = a
  form.value = { name: a.name, email: a.email, role: a.role, password: '', unlock: false }
  dialogOpen.value = true
}

function generatePassword() {
  const upper = 'ABCDEFGHJKLMNPQRSTUVWXYZ'
  const lower = 'abcdefghijkmnopqrstuvwxyz'
  const digits = '23456789'
  const all = upper + lower + digits + '!@#$'
  // Crypto-strength randomness (Math.random is predictable). Modulo bias over <70 characters is negligible here.
  const rnd = (n: number) => crypto.getRandomValues(new Uint32Array(1))[0]! % n
  const pick = (s: string) => s[rnd(s.length)]!
  const chars = [pick(upper), pick(lower), pick(digits), pick(upper), pick(lower), pick(digits)]
  while (chars.length < 14) chars.push(pick(all))
  for (let i = chars.length - 1; i > 0; i--) {
    const j = rnd(i + 1)
    ;[chars[i], chars[j]] = [chars[j]!, chars[i]!]
  }
  form.value.password = chars.join('')
}

async function copyPassword() {
  if (!form.value.password) return
  try {
    await navigator.clipboard.writeText(form.value.password)
    toast.add({ severity: 'success', summary: 'Đã sao chép mật khẩu', life: 2500 })
  }
  catch {
    toast.add({ severity: 'warn', summary: 'Trình duyệt chặn sao chép', detail: 'Hãy chọn và sao chép bằng tay.', life: 3500 })
  }
}

async function saveAccount() {
  accountBusy.value = true
  try {
    if (editing.value) {
      await api.put(`security/accounts/${editing.value.id}`, {
        name: form.value.name,
        email: form.value.email.trim(),
        role: form.value.role,
        newPassword: form.value.password.trim() || null,
        unlock: form.value.unlock,
      })
      toast.add({ severity: 'success', summary: 'Đã cập nhật tài khoản', life: 2500 })
    }
    else {
      await api.post('security/accounts', {
        name: form.value.name,
        email: form.value.email,
        role: form.value.role,
        password: form.value.password,
      })
      toast.add({ severity: 'success', summary: 'Đã tạo tài khoản mới', life: 3000 })
    }
    dialogOpen.value = false
    await load()
  }
  finally { accountBusy.value = false }
}

const ownerCount = computed(() => accounts.value.filter(a => a.role === 'Owner').length)
function canDelete(a: AdminAccount) {
  if (a.isSelf) return false
  if (a.role === 'Owner' && ownerCount.value <= 1) return false
  return true
}

function removeAccount(a: AdminAccount) {
  confirm.require({
    header: `Xóa tài khoản ${a.name || a.email}?`,
    message: 'Người này sẽ không thể đăng nhập vào trang quản trị nữa.',
    acceptProps: { label: 'Xóa tài khoản', severity: 'danger' },
    rejectProps: { label: 'Huỷ', severity: 'secondary', outlined: true },
    accept: async () => {
      await api.del(`security/accounts/${a.id}`)
      toast.add({ severity: 'success', summary: 'Đã xóa tài khoản', life: 2500 })
      await load()
    },
  })
}

const when = (iso: string | null) =>
  iso ? new Date(iso).toLocaleString('vi-VN', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit', year: 'numeric' }) : 'Chưa đăng nhập'

const eventIcon = (kind: string) => {
  if (kind.startsWith('login-')) return kind === 'login-new-device' ? 'ph:device-mobile-camera-duotone' : 'ph:warning-duotone'
  if (kind === 'login') return 'ph:sign-in-duotone'
  if (kind.startsWith('2fa')) return 'ph:shield-check-duotone'
  if (kind.startsWith('account')) return 'ph:users-three-duotone'
  if (kind === 'backup-downloaded') return 'ph:cloud-arrow-down-duotone'
  return 'ph:key-duotone'
}

const inspector = useInspector()
watchEffect(() => {
  const ov = overview.value
  inspector.value = {
    stats: ov
      ? [
          { label: 'Bật xác minh 2 bước', value: ov.twoFactorEnabledCount, total: Math.max(ov.totalAccounts, 1) },
          { label: 'Cảnh báo khẩn cấp chưa xem', value: ov.unreadCriticalAlerts, total: Math.max(ov.unreadCriticalAlerts, 1) },
        ]
      : [],
    selected: null,
    tips: [
      'Mọi lần đăng nhập được ghi tại đây. Lần đăng nhập từ máy mới còn hiện ở Thông báo để bạn kiểm tra.',
      'Nên tạo riêng tài khoản Người phát triển (Developer) cho người làm web và Chủ phòng tập (Owner) cho anh Cương.',
      'Hệ thống tự giữ một tài khoản Chủ phòng tập cuối cùng để tránh tự khóa khỏi trang quản trị.',
    ],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Bảo mật</h1>
        <p class="muted">Tổng quan an toàn, quản lý tài khoản quản trị, chống spam thông báo và lịch sử đăng nhập 90 ngày gần nhất.</p>
      </div>
    </header>

    <!-- 1. 7-day Security & Anti-Spam Overview -->
    <section v-if="overview" class="panel">
      <dl class="stat-row">
        <div>
          <dt>Tài khoản bật 2 bước</dt>
          <dd>{{ overview.twoFactorEnabledCount }} / {{ overview.totalAccounts }}</dd>
        </div>
        <div :class="{ 'is-warn': overview.failedLogins7d > 0 }">
          <dt>Lần sai mật khẩu (7 ngày)</dt>
          <dd>{{ overview.failedLogins7d }}</dd>
        </div>
        <div>
          <dt>Tin & email rác đã chặn (7 ngày)</dt>
          <dd>{{ overview.formSpam7d + overview.emailSpam7d }}</dd>
        </div>
        <div :class="{ 'is-warn': overview.lockedAccountsCount > 0 }">
          <dt>Tài khoản đang bị khóa</dt>
          <dd>{{ overview.lockedAccountsCount }}</dd>
        </div>
      </dl>
    </section>

    <!-- Backup download -->
    <section id="sao-luu" class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:cloud-arrow-down-duotone" /> Sao lưu dữ liệu</h2>
        <PButton label="Tải bản sao lưu" size="small" :loading="backingUp" @click="downloadBackup"><template #icon><Icon name="ph:download-simple" /></template></PButton>
      </div>
      <p v-if="overview" class="backup-status">
        <span class="chip" :class="backupDue ? 'chip--warn' : 'chip--good'">{{ backupDue ? 'Nên tải bản mới' : 'Đã sao lưu' }}</span>
        <template v-if="overview.lastBackupAt">Bản gần nhất: {{ when(overview.lastBackupAt) }}<template v-if="overview.lastBackupBy"> · {{ overview.lastBackupBy }}</template></template>
        <template v-else>Chưa tải bản sao lưu nào.</template>
      </p>
      <p class="muted">Một file .zip gồm yêu cầu tư vấn, đánh giá, nội dung trang web, hộp thư và toàn bộ ảnh (không gồm mật khẩu). Cất vào Google Drive riêng và tải bản mới mỗi tháng; báo cáo email sẽ nhắc khi đến hạn.</p>
    </section>

    <!-- 2. Admin Accounts & Roles -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:users-three-duotone" /> Tài khoản quản trị ({{ accounts.length }})</h2>
        <PButton label="Thêm tài khoản" size="small" severity="secondary" outlined @click="openAdd"><template #icon><Icon name="ph:plus" /></template></PButton>
      </div>
      <p class="muted">Mỗi người dùng một tài khoản riêng để lịch sử thay đổi và đăng nhập ghi nhận rõ ràng.</p>

      <div v-if="accounts.length" class="acc-list">
        <div v-for="a in accounts" :key="a.id" class="acc-row">
          <UserAvatar :avatar="a.avatar" />
          <div class="acc-row__info">
            <p class="acc-row__name">
              <strong>{{ a.name || a.email }}</strong>
              <span v-if="a.isSelf" class="chip">Bạn</span>
              <span class="chip" :class="a.role === 'Owner' ? 'chip--good' : ''">{{ roleLabel(a.role) }}</span>
              <span class="chip" :class="a.twoFactorEnabled ? 'chip--good' : 'chip--warn'">{{ a.twoFactorEnabled ? 'Đã bật 2FA' : 'Chưa bật 2FA' }}</span>
              <span v-if="a.isLockedOut" class="chip chip--danger">Đang khóa</span>
            </p>
            <p class="muted acc-row__meta">{{ a.email }} · Đăng nhập gần nhất: {{ when(a.lastLoginAt) }}</p>
          </div>
          <div class="row-actions">
            <PButton label="Sửa" severity="secondary" text size="small" @click="openEdit(a)"><template #icon><Icon name="ph:pencil-simple" /></template></PButton>
            <PButton v-tooltip.top="canDelete(a) ? 'Xóa tài khoản' : 'Không thể xóa chính mình hoặc Chủ phòng tập cuối cùng'" severity="danger" text size="small" :disabled="!canDelete(a)" aria-label="Xóa" @click="removeAccount(a)"><Icon name="ph:trash" /></PButton>
          </div>
        </div>
      </div>
      <p v-else-if="loading" class="muted">Đang tải…</p>
    </section>

    <!-- 3. Anti-spam thresholds & critical security alerts -->
    <section v-if="overview" class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:sliders-horizontal-duotone" /> Quy tắc cảnh báo & chống spam</h2>
        <PButton
          :label="showSecurityRules ? 'Thu gọn' : 'Tùy chỉnh thêm'"
          size="small"
          severity="secondary"
          outlined
          @click="showSecurityRules = !showSecurityRules"
        >
          <template #icon><Icon :name="showSecurityRules ? 'ph:caret-up' : 'ph:sliders-horizontal'" /></template>
        </PButton>
      </div>
      <p class="muted">Mặc định đã đặt sẵn ngưỡng an toàn để Thông báo không bị làm phiền bởi lỗi gõ nhầm hay quét lẻ tẻ.</p>

      <ul class="summary-list">
        <li><Icon name="ph:password-duotone" /> <div><strong>Sai mật khẩu:</strong> Cảnh báo từ <strong>{{ settingsForm.wrongPasswordAlertThreshold }} lần / giờ</strong>; tự khóa 15 phút ở lần thứ 5.</div></li>
        <li><Icon name="ph:funnel-duotone" /> <div><strong>Chặn quét tốc độ cao:</strong> Tự chặn âm thầm; chỉ báo khi vượt <strong>{{ settingsForm.rateLimitAlertThreshold }} lượt / 24 giờ</strong>.</div></li>
        <li><Icon name="ph:envelope-simple-duotone" /> <div><strong>Email khẩn cấp:</strong> Gửi ngay cho <strong>{{ securityWhoSummary }}</strong>.</div></li>
        <li><Icon name="ph:device-mobile-duotone" /> <div><strong>Đăng nhập máy mới & đổi tài khoản:</strong> {{ activitySummary }} Luôn hiện trong Thông báo.</div></li>
      </ul>

      <div v-if="showSecurityRules" class="adv-body">
        <div class="form-grid form-grid--2">
          <AdminField label="Báo khi sai mật khẩu (lần / 1 giờ)" hint="Từ số lần này mới hiện Cảnh báo trong Thông báo (lần 5 luôn khóa 15 phút).">
            <PInputNumber v-model="settingsForm.wrongPasswordAlertThreshold" :min="2" :max="10" show-buttons fluid />
          </AdminField>
          <AdminField label="Báo khi bị quét tốc độ cao (lượt / 24 giờ)" hint="Chặn lẻ tẻ tự xử lý im lặng; chỉ báo khi vượt ngưỡng này.">
            <PInputNumber v-model="settingsForm.rateLimitAlertThreshold" :min="5" :max="500" show-buttons fluid />
          </AdminField>
        </div>
        <div class="sec-flags">
          <label class="flag-row"><PCheckbox v-model="settingsForm.securityNotifyOwner" binary /> Gửi email khẩn cấp cho Chủ phòng tập (danh sách Khách hỏi tư vấn ở trang Email)</label>
          <label class="flag-row"><PCheckbox v-model="settingsForm.securityNotifyDeveloper" binary /> Gửi email khẩn cấp cho Người phát triển (danh sách Cảnh báo kỹ thuật ở trang Email)</label>
        </div>
        <AdminField label="Email khi đăng nhập từ máy mới hoặc có thay đổi tài khoản quản trị" hint="Thường là bạn đổi điện thoại hay trình duyệt, nên mặc định chỉ báo cho người phát triển để không làm phiền chủ phòng tập.">
          <PSelect v-model="settingsForm.accountActivityEmails" :options="activityOptions" option-label="label" option-value="value" fluid class="activity-select" />
        </AdminField>
        <div class="page__actions">
          <PButton label="Khôi phục mặc định" severity="secondary" outlined @click="resetSecurityDefaults"><template #icon><Icon name="ph:arrow-counter-clockwise" /></template></PButton>
        </div>
      </div>
    </section>

    <!-- 4. Login & Security Activity Log -->
    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:clock-counter-clockwise-duotone" /> Lịch sử đăng nhập & hoạt động bảo mật</h2>
        <NuxtLink to="/admin/tai-khoan" class="more">Đổi mật khẩu / 2FA →</NuxtLink>
      </div>
      <AdminEmpty v-if="!loading && !overview?.events.length" icon="ph:shield-duotone" title="Chưa có nhật ký" text="Các lần đăng nhập, đổi mật khẩu, bật/tắt 2 bước hoặc chỉnh tài khoản sẽ ghi ở đây (giữ 90 ngày)." />
      <ul v-else-if="overview" class="sec-log">
        <li v-for="ev in overview.events" :key="ev.id" class="sec-ev">
          <Icon :name="eventIcon(ev.kind)" class="sec-ev__icon" />
          <div class="sec-ev__body">
            <p class="sec-ev__title">
              <strong>{{ ev.actorName }}</strong> · {{ ev.summary }}
              <span v-if="ev.kind === 'login-new-device'" class="chip chip--warn">Thiết bị mới</span>
            </p>
            <p class="muted sec-ev__meta">
              {{ when(ev.at) }} · {{ ev.actorEmail }}<template v-if="ev.device"> · {{ ev.device }}</template><template v-if="ev.ip"> · IP {{ ev.ip }}</template>
            </p>
          </div>
        </li>
      </ul>
    </section>

    <!-- Add / Edit Account Modal -->
    <PDialog :visible="dialogOpen" modal :header="editing ? 'Sửa tài khoản quản trị' : 'Thêm tài khoản quản trị'" :style="{ width: 'min(32rem, 95vw)' }" @update:visible="closeAccount">
      <form class="dlg-form" @submit.prevent="saveAccount">
        <AdminField label="Tên hiển thị" required>
          <PInputText v-model="form.name" placeholder="Ví dụ: Anh Cương" maxlength="80" fluid />
        </AdminField>
        <AdminField label="Email đăng nhập" required :hint="editing && form.email.trim().toLowerCase() !== editing.email.toLowerCase() ? 'Lần đăng nhập sau dùng email mới. Mật khẩu và Xác minh 2 bước giữ nguyên.' : undefined">
          <PInputText v-model="form.email" type="email" placeholder="ten@gmail.com" maxlength="254" fluid />
        </AdminField>
        <AdminField label="Vai trò" :hint="roleHint(form.role)">
          <PSelect v-model="form.role" :options="roles" option-label="label" option-value="value" fluid />
        </AdminField>
        <AdminField
          :label="editing ? 'Đặt mật khẩu mới (để trống nếu giữ nguyên)' : 'Mật khẩu khởi tạo'"
          :required="!editing"
          hint="Ít nhất 10 ký tự, có chữ hoa, chữ thường và số."
        >
          <div class="pw-gen">
            <PInputText v-model="form.password" type="text" autocomplete="new-password" placeholder="Ít nhất 10 ký tự…" fluid />
            <PButton type="button" label="Tạo ngẫu nhiên" severity="secondary" outlined size="small" @click="generatePassword" />
            <PButton v-if="form.password" type="button" v-tooltip.top="'Sao chép mật khẩu'" severity="secondary" outlined size="small" aria-label="Sao chép" @click="copyPassword"><Icon name="ph:copy" /></PButton>
          </div>
        </AdminField>
        <label v-if="editing?.isLockedOut" class="flag-row">
          <PCheckbox v-model="form.unlock" binary /> Mở khóa tài khoản này ngay
        </label>
        <div class="page__actions">
          <PButton type="submit" :label="editing ? 'Lưu thay đổi' : 'Tạo tài khoản'" :loading="accountBusy" />
          <PButton type="button" label="Huỷ" severity="secondary" outlined @click="closeAccount" />
        </div>
      </form>
    </PDialog>
  </div>
</template>

<style scoped>

.acc-list { display: grid; }
.acc-row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.65rem 1rem; padding: 0.75rem 0; border-bottom: 1px solid var(--line); }
.acc-row:last-child { border-bottom: 0; }
.acc-row__info { flex: 1 1 14rem; min-width: 0; display: grid; gap: 0.25rem; }
.acc-row__name { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.acc-row__meta { font-size: 0.82rem; word-break: break-word; }
.chip--danger { background: color-mix(in srgb, #c0392b 16%, var(--surface)); color: #b42318; }
html.dark .chip--danger { color: #f87171; }

.backup-status { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; font-size: 0.92rem; margin-bottom: 0.35rem; }

.sec-flags { display: grid; gap: 0.45rem; }
.flag-row { display: flex; align-items: flex-start; gap: 0.55rem; font-size: 0.92rem; }
.more { font-size: 0.88rem; }

.sec-log { list-style: none; margin: 0; padding: 0; display: grid; }
.sec-ev { display: flex; align-items: flex-start; gap: 0.75rem; padding: 0.7rem 0; border-bottom: 1px dashed var(--line); }
.sec-ev:last-child { border-bottom: 0; }
.sec-ev__icon { font-size: 1.25rem; color: var(--accent); margin-top: 0.15rem; flex-shrink: 0; }
.sec-ev__body { min-width: 0; display: grid; gap: 0.2rem; }
.sec-ev__title { display: flex; flex-wrap: wrap; align-items: center; gap: 0.45rem; font-size: 0.92rem; }
.sec-ev__meta { font-size: 0.8rem; word-break: break-word; }

.dlg-form { display: grid; grid-template-columns: minmax(0, 1fr); gap: 0.9rem; }
.pw-gen { display: flex; flex-wrap: wrap; gap: 0.45rem; align-items: center; }
.pw-gen > :deep(.p-inputtext) { flex: 1; min-width: 11rem; }
</style>
