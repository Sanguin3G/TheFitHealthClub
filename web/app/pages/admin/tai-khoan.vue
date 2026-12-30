<script setup lang="ts">
import QRCode from 'qrcode'
import { useToast } from 'primevue/usetoast'
import type { AdminMe } from '~/types/admin'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const toast = useToast()
const me = useState<AdminMe | null>('admin-me')

const roleLabels: Record<string, string> = {
  Owner: 'Chủ phòng tập',
  Developer: 'Người phát triển',
  Staff: 'Quản lý nội dung',
}
const myRoleLabel = computed(() => roleLabels[me.value?.roles?.[0] ?? 'Owner'] ?? 'Quản lý')

// ── Profile display name ──
const displayName = ref(me.value?.name ?? '')
watch(() => me.value?.name, (n) => { if (n !== undefined && !profileBusy.value) displayName.value = n })
const profileBusy = ref(false)
// '' is the gym's logo, the way the API takes it.
const avatar = ref(me.value?.avatar ?? '')
watch(() => me.value?.avatar, (a) => { if (!profileBusy.value) avatar.value = a ?? '' })
// Three belong to a role, the rest to a job at the gym.
const avatars = computed(() => [{ key: '', label: 'The Fit (mặc định)' }, ...avatarChoices.filter(a => !a.role || me.value?.roles.includes(a.role))])
const profileChanged = computed(() => displayName.value.trim() !== (me.value?.name ?? '') || avatar.value !== (me.value?.avatar ?? ''))
async function saveProfile() {
  const clean = displayName.value.trim()
  if (!clean) {
    toast.add({ severity: 'warn', summary: 'Tên hiển thị không được để trống', life: 3000 })
    return
  }
  profileBusy.value = true
  try {
    const updated = await api.put<AdminMe>('auth/profile', { name: clean, avatar: avatar.value })
    me.value = updated
    displayName.value = updated.name
    toast.add({ severity: 'success', summary: 'Đã cập nhật thông tin hiển thị', life: 2500 })
  }
  finally { profileBusy.value = false }
}

// ── Password ──
const current = ref('')
const next = ref('')
const repeat = ref('')
const pwBusy = ref(false)
async function changePassword() {
  if (next.value !== repeat.value) {
    toast.add({ severity: 'warn', summary: 'Hai mật khẩu mới không khớp', life: 4000 })
    return
  }
  pwBusy.value = true
  try {
    await api.post('auth/password', { current: current.value, next: next.value })
    current.value = next.value = repeat.value = ''
    toast.add({ severity: 'success', summary: 'Đã đổi mật khẩu', detail: 'Các thiết bị khác sẽ tự đăng xuất trong vòng 1 phút. Máy này vẫn giữ đăng nhập.', life: 6000 })
  }
  finally { pwBusy.value = false }
}

// ── Recovery email: where "Quên mật khẩu?" sends its link. The new address proves itself with a code first. ──
const rec = reactive({ open: false, email: '', password: '', code: '', sent: false, busy: false })
function openRecovery() { Object.assign(rec, { open: true, email: me.value?.recoveryEmail ?? '', password: '', code: '', sent: false }) }
async function saveRecovery(address = rec.email.trim()) {
  rec.busy = true
  try {
    if (rec.sent) await api.post('auth/recovery-email/confirm', { email: address, code: rec.code })
    else await api.post('auth/recovery-email', { email: address, password: rec.password })
    if (address && !rec.sent) { rec.sent = true; return }
    me.value = await api.get<AdminMe>('auth/me')
    rec.open = false
    toast.add({ severity: 'success', summary: address ? 'Đã lưu email khôi phục' : 'Đã bỏ email khôi phục', life: 3000 })
  }
  catch { /* the reason is already in a toast */ }
  finally { rec.busy = false }
}

// ── Other devices ──
const othersBusy = ref(false)
async function signOutOthers() {
  othersBusy.value = true
  try {
    await api.post('auth/sign-out-others')
    toast.add({ severity: 'success', summary: 'Đã đăng xuất các thiết bị khác', detail: 'Có hiệu lực trong vòng 1 phút. Máy này vẫn giữ đăng nhập.', life: 6000 })
  }
  finally { othersBusy.value = false }
}

// ── 2-step verification (authenticator app) ──
const tf = ref<{ enabled: boolean, sharedKey: string | null, authenticatorUri: string | null, recoveryCodesLeft: number }>()
const qr = ref('')
async function loadTwoFactor() {
  tf.value = await api.get('auth/2fa')
  qr.value = tf.value?.authenticatorUri ? await QRCode.toDataURL(tf.value.authenticatorUri, { margin: 1, width: 180 }) : ''
}
onMounted(loadTwoFactor)

const code = ref('')
const useRecovery = ref(false)
const busy = ref(false)
const error = ref('')
// When 2FA is on, the two things that need a code: new recovery codes, or turning it off.
const action = ref<'codes' | 'disable' | null>(null)
function start(a: typeof action.value) {
  action.value = a
  code.value = ''
  useRecovery.value = false
  error.value = ''
}
watch(useRecovery, () => { code.value = ''; error.value = '' })

/** Runs a request that needs a code; a wrong code shows under the field instead of a toast. */
async function withCode<T>(run: () => Promise<T>): Promise<T | undefined> {
  error.value = ''
  busy.value = true
  try { return await run() }
  catch (e) {
    const x = explain(e)
    error.value = (e as { statusCode?: number }).statusCode === 400 ? x.detail.replace(/^Mã xác minh: /, '') : `${x.title}. ${x.detail}`
  }
  finally { busy.value = false }
}

// Shown once, right after they're made; the owner saves them before moving on.
const recovery = ref<string[]>([])
const savedCodes = ref(false)

async function enable() {
  const result = await withCode(() => api.post<{ recoveryCodes: string[] }>('auth/2fa/enable', { code: code.value }, true))
  if (!result) return
  recovery.value = result.recoveryCodes
  savedCodes.value = false
  code.value = ''
  if (me.value) me.value.twoFactorEnabled = true
  await loadTwoFactor()
}

async function confirmAction() {
  if (action.value === 'codes') {
    const result = await withCode(() => api.post<{ recoveryCodes: string[] }>('auth/2fa/recovery-codes', { code: code.value }, true))
    if (!result) return
    recovery.value = result.recoveryCodes
    savedCodes.value = false
  }
  else {
    const ok = await withCode(() => api.post('auth/2fa/disable', { code: code.value }, true).then(() => true))
    if (!ok) return
    recovery.value = []
    if (me.value) me.value.twoFactorEnabled = false
    toast.add({ severity: 'warn', summary: 'Đã tắt xác minh 2 bước', detail: 'Đăng nhập giờ chỉ cần mật khẩu. Nên bật lại khi có điện thoại mới.', life: 6000 })
  }
  action.value = null
  code.value = ''
  await loadTwoFactor()
}

const codeReady = computed(() => (useRecovery.value ? code.value.trim().length >= 8 : code.value.length === 6))
const groupedKey = computed(() => tf.value?.sharedKey?.toLowerCase().match(/.{1,4}/g)?.join(' ') ?? '')

async function copy(text: string, what: string) {
  try {
    await navigator.clipboard.writeText(text)
    toast.add({ severity: 'success', summary: `Đã sao chép ${what}`, life: 2500 })
  }
  catch {
    toast.add({ severity: 'warn', summary: 'Trình duyệt chặn sao chép', detail: 'Hãy chọn và chép bằng tay.', life: 4000 })
  }
}
function downloadCodes() {
  const text = [
    'The Fit · Mã khôi phục trang quản trị',
    `Tài khoản: ${me.value?.email ?? ''}`,
    `Tạo lúc: ${new Date().toLocaleString('vi-VN')}`,
    '',
    ...recovery.value,
    '',
    'Mỗi mã dùng được một lần, thay cho mã 6 số khi mất điện thoại.',
    'Cất ở nơi an toàn, không lưu chung với điện thoại.',
  ].join('\n')
  const a = document.createElement('a')
  a.href = URL.createObjectURL(new Blob([text], { type: 'text/plain;charset=utf-8' }))
  a.download = 'thefit-ma-khoi-phuc.txt'
  a.click()
  URL.revokeObjectURL(a.href)
  savedCodes.value = true
}

const inspector = useInspector()
watchEffect(() => {
  inspector.value = {
    stats: [
      { label: 'Xác minh 2 bước', value: tf.value?.enabled ? 1 : 0, total: 1 },
      ...(tf.value?.enabled ? [{ label: 'Mã khôi phục còn lại', value: tf.value.recoveryCodesLeft, total: 8 }] : []),
    ],
    selected: null,
    tips: [
      'Mật khẩu nên dài (từ 12 ký tự), không dùng lại ở nơi khác.',
      'Sai mật khẩu 5 lần liên tiếp sẽ khóa đăng nhập 15 phút.',
      'Mã khôi phục: cất ở nơi an toàn, không lưu chung với điện thoại; mỗi mã chỉ dùng được một lần.',
      'Quên mật khẩu? Bấm "Quên mật khẩu?" ở trang đăng nhập để nhận link qua email.',
      'Mất cả điện thoại lẫn mã khôi phục? Người phát triển có thể đặt lại tài khoản từ Railway.',
    ],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Tài khoản</h1>
        <p class="muted">Đổi tên hiển thị, ảnh đại diện, mật khẩu, email khôi phục và cài đặt xác minh 2 bước cho tài khoản của bạn.</p>
      </div>
    </header>

    <section class="panel">
      <div class="panel__head">
        <h2><Icon name="ph:identification-card-duotone" /> Thông tin hiển thị</h2>
        <span class="chip chip--good">{{ myRoleLabel }}</span>
      </div>
      <form class="form-grid form-grid--2" @submit.prevent="saveProfile">
        <AdminField label="Email đăng nhập">
          <PInputText :model-value="me?.email ?? ''" disabled fluid />
        </AdminField>
        <AdminField label="Tên hiển thị" hint="Hiện ở góc trái màn hình và trong lịch sử thay đổi / bảo mật.">
          <PInputText v-model="displayName" maxlength="80" placeholder="Ví dụ: Anh Cương" fluid />
        </AdminField>
        <fieldset class="avatars span-all">
          <legend>Ảnh đại diện</legend>
          <label v-for="a in avatars" :key="a.key" class="avatars__item">
            <input v-model="avatar" type="radio" name="avatar" :value="a.key">
            <UserAvatar :avatar="a.key" />
            <span>{{ a.label }}</span>
          </label>
        </fieldset>
        <div class="page__actions span-all">
          <PButton type="submit" label="Lưu" :loading="profileBusy" :disabled="!displayName.trim() || !profileChanged"><template #icon><Icon name="ph:floppy-disk" /></template></PButton>
        </div>
      </form>
    </section>

    <section class="panel">
      <h2><Icon name="ph:password-duotone" /> Đổi mật khẩu</h2>
      <form class="form-grid form-grid--2" @submit.prevent="changePassword">
        <AdminField label="Mật khẩu hiện tại" class="span-all"><PPassword v-model="current" :feedback="false" toggle-mask autocomplete="current-password" fluid /></AdminField>
        <AdminField label="Mật khẩu mới" hint="Ít nhất 10 ký tự, có chữ hoa, chữ thường và số."><PPassword v-model="next" toggle-mask autocomplete="new-password" fluid /></AdminField>
        <AdminField label="Nhập lại mật khẩu mới"><PPassword v-model="repeat" :feedback="false" toggle-mask autocomplete="new-password" fluid /></AdminField>
        <div class="page__actions span-all">
          <PButton type="submit" label="Đổi mật khẩu" :loading="pwBusy" />
          <small class="muted">Các thiết bị khác sẽ tự đăng xuất.</small>
        </div>
      </form>
    </section>

    <section class="panel">
      <div class="panel__head tf-head">
        <h2><Icon name="ph:envelope-simple-duotone" /> Khi quên mật khẩu</h2>
        <span class="chip" :class="me?.resetEmail ? 'chip--good' : 'chip--warn'">
          <Icon :name="me?.resetEmail ? 'ph:check-circle-fill' : 'ph:warning-circle-fill'" /> {{ me?.resetEmail ? 'Đã sẵn sàng' : 'Cần thêm email' }}
        </span>
      </div>
      <p v-if="me?.resetEmail">Bấm "Quên mật khẩu?" ở trang đăng nhập, link đặt lại sẽ gửi tới <strong>{{ me.resetEmail }}</strong>.</p>
      <p v-else>
        Email đăng nhập của bạn là hộp thư của trang web, nằm ngay trong trang quản trị này. Khi quên mật khẩu bạn sẽ không mở được nó,
        nên hãy thêm một email riêng (vd. Gmail) để nhận link.
      </p>
      <div v-if="!rec.open" class="row-actions">
        <PButton :label="me?.recoveryEmail ? 'Đổi email khôi phục' : 'Thêm email khôi phục'" :severity="me?.resetEmail ? 'secondary' : undefined" :outlined="!!me?.resetEmail" @click="openRecovery" />
      </div>
      <form v-else class="form-grid form-grid--2" @submit.prevent="saveRecovery()">
        <template v-if="!rec.sent">
          <AdminField label="Email khôi phục"><PInputText v-model="rec.email" type="email" autocomplete="email" placeholder="ten@gmail.com" required fluid /></AdminField>
          <AdminField label="Mật khẩu hiện tại"><PPassword v-model="rec.password" :feedback="false" toggle-mask autocomplete="current-password" required fluid /></AdminField>
        </template>
        <AdminField v-else class="span-all" label="Mã 6 số trong email" :hint="`Vừa gửi tới ${rec.email}. Chưa thấy? Xem cả mục Spam.`">
          <PInputOtp v-model="rec.code" :length="6" integer-only />
        </AdminField>
        <div class="page__actions span-all">
          <PButton type="submit" :label="rec.sent ? 'Xác nhận' : 'Gửi mã xác nhận'" :loading="rec.busy" :disabled="rec.sent ? rec.code.length < 6 : !rec.email.trim() || !rec.password" />
          <PButton v-if="me?.recoveryEmail && !rec.sent" label="Bỏ email này" severity="danger" text :disabled="!rec.password || rec.busy" @click="saveRecovery('')" />
          <PButton label="Huỷ" severity="secondary" text @click="rec.open = false" />
        </div>
      </form>
    </section>

    <section v-if="tf" class="panel">
      <div class="panel__head tf-head">
        <h2><Icon name="ph:shield-check-duotone" /> Xác minh 2 bước</h2>
        <span class="chip" :class="tf.enabled ? 'chip--good' : 'chip--warn'">
          <Icon :name="tf.enabled ? 'ph:check-circle-fill' : 'ph:warning-circle-fill'" /> {{ tf.enabled ? 'Đang bật' : 'Chưa bật' }}
        </span>
      </div>

      <!-- Recovery codes: shown once, right after turning on or making new ones. -->
      <div v-if="recovery.length" class="codes-box" role="region" aria-label="Mã khôi phục">
        <p class="codes-box__title"><Icon name="ph:key-duotone" /> Lưu 8 mã khôi phục này ngay</p>
        <p class="muted">
          Nếu mất điện thoại, mỗi mã dùng thay mã 6 số được <strong>một lần</strong>. Mã chỉ hiện lần này:
          tải về hoặc sao chép, rồi cất ở nơi an toàn, không lưu chung với điện thoại.
        </p>
        <ol class="codes"><li v-for="c in recovery" :key="c">{{ c }}</li></ol>
        <div class="row-actions">
          <PButton label="Tải về (.txt)" @click="downloadCodes"><template #icon><Icon name="ph:download-simple" /></template></PButton>
          <PButton label="Sao chép" severity="secondary" outlined @click="copy(recovery.join('\n'), 'mã khôi phục'); savedCodes = true"><template #icon><Icon name="ph:copy" /></template></PButton>
          <PButton label="Tôi đã lưu xong" severity="secondary" text :disabled="!savedCodes" @click="recovery = []" />
        </div>
      </div>

      <!-- On -->
      <template v-if="tf.enabled">
        <p>Mỗi lần đăng nhập cần thêm <strong>mã 6 số</strong> từ ứng dụng xác thực trên điện thoại của bạn.</p>
        <p class="tf-left" :class="{ 'is-low': tf.recoveryCodesLeft <= 3 }">
          <Icon :name="tf.recoveryCodesLeft <= 3 ? 'ph:warning-duotone' : 'ph:key-duotone'" />
          <span>
            Còn <strong>{{ tf.recoveryCodesLeft }}/8</strong> mã khôi phục.
            <template v-if="tf.recoveryCodesLeft === 0">Đã hết: hãy tạo mã mới ngay.</template>
            <template v-else-if="tf.recoveryCodesLeft <= 3">Sắp hết: nên tạo mã mới.</template>
          </span>
        </p>

        <div v-if="!action" class="row-actions">
          <PButton label="Tạo mã khôi phục mới" severity="secondary" outlined @click="start('codes')"><template #icon><Icon name="ph:arrows-clockwise" /></template></PButton>
          <PButton label="Tắt xác minh 2 bước" severity="danger" text @click="start('disable')" />
        </div>

        <form v-else class="tf-confirm" @submit.prevent="confirmAction">
          <p>
            <strong>{{ action === 'codes' ? 'Tạo mã khôi phục mới' : 'Tắt xác minh 2 bước' }}:</strong>
            {{ action === 'codes' ? 'các mã cũ sẽ không dùng được nữa.' : 'đăng nhập sẽ chỉ cần mật khẩu.' }}
            Nhập mã để xác nhận.
          </p>
          <AdminField :label="useRecovery ? 'Mã khôi phục' : 'Mã 6 số từ ứng dụng xác thực'">
            <PInputOtp v-if="!useRecovery" v-model="code" :length="6" integer-only />
            <PInputText v-else v-model="code" autocomplete="one-time-code" placeholder="xxxxx-xxxxx" class="tf-recovery" />
          </AdminField>
          <button type="button" class="link-switch" @click="useRecovery = !useRecovery">
            {{ useRecovery ? 'Dùng mã 6 số từ ứng dụng' : 'Mất điện thoại? Dùng mã khôi phục' }}
          </button>
          <PMessage v-if="error" severity="error" size="small" :closable="false">{{ error }}</PMessage>
          <div class="row-actions">
            <PButton type="submit" :label="action === 'codes' ? 'Tạo mã mới' : 'Tắt xác minh 2 bước'" :severity="action === 'disable' ? 'danger' : undefined" :loading="busy" :disabled="!codeReady" />
            <PButton label="Huỷ" severity="secondary" text @click="action = null" />
          </div>
        </form>
      </template>

      <!-- Off: set up in three steps -->
      <template v-else>
        <p class="muted">Nên bật: kể cả khi lộ mật khẩu, người khác vẫn không đăng nhập được nếu không có điện thoại của bạn.</p>
        <ol class="tf-steps">
          <li>
            <span class="tf-steps__n" aria-hidden="true">1</span>
            <div>
              <strong>Cài ứng dụng xác thực trên điện thoại</strong>
              <p class="muted">Google Authenticator hoặc Microsoft Authenticator (dễ dùng nhất), hay Aegis, Proton Pass, 1Password.</p>
            </div>
          </li>
          <li>
            <span class="tf-steps__n" aria-hidden="true">2</span>
            <div>
              <strong>Mở ứng dụng, chọn thêm tài khoản và quét mã QR</strong>
              <img v-if="qr" :src="qr" alt="Mã QR để thêm The Fit Admin vào ứng dụng xác thực" class="qr" width="180" height="180">
              <p class="muted tf-key">
                Không quét được? Chọn "Nhập khóa" trong ứng dụng và gõ:
              </p>
              <p class="tf-keyrow">
                <code>{{ groupedKey }}</code>
                <button type="button" class="link-switch" @click="copy(tf.sharedKey ?? '', 'khóa')"><Icon name="ph:copy" /> Sao chép</button>
              </p>
            </div>
          </li>
          <li>
            <span class="tf-steps__n" aria-hidden="true">3</span>
            <form class="tf-confirm" @submit.prevent="enable">
              <strong>Nhập mã 6 số ứng dụng đang hiện</strong>
              <PInputOtp v-model="code" :length="6" integer-only />
              <PMessage v-if="error" severity="error" size="small" :closable="false">{{ error }}</PMessage>
              <div class="row-actions">
                <PButton type="submit" label="Bật xác minh 2 bước" :loading="busy" :disabled="code.length < 6" />
              </div>
            </form>
          </li>
        </ol>
      </template>
    </section>

    <section class="panel">
      <h2><Icon name="ph:devices-duotone" /> Thiết bị đang đăng nhập</h2>
      <p class="muted">
        Lỡ đăng nhập trên máy lạ, quên đăng xuất ở máy người khác hay mất điện thoại? Đăng xuất mọi nơi khác;
        máy này vẫn giữ đăng nhập.
      </p>
      <div class="row-actions">
        <PButton label="Đăng xuất mọi thiết bị khác" severity="secondary" outlined :loading="othersBusy" @click="signOutOthers"><template #icon><Icon name="ph:sign-out" /></template></PButton>
      </div>
    </section>
  </div>
</template>

<style scoped>
.tf-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.5rem; }
.row-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem; }
.page__actions small { align-self: center; }

.avatars { display: grid; grid-template-columns: repeat(auto-fill, minmax(6rem, 1fr)); gap: 0.5rem; border: 0; margin: 0; padding: 0; min-width: 0; }
.avatars legend { padding: 0; margin-bottom: 0.5rem; font-size: 0.88rem; font-weight: 500; }
.avatars__item { --avatar: 4.5rem; position: relative; display: grid; justify-items: center; align-content: start; gap: 0.5rem; padding: 0.8rem 0.4rem 0.6rem; border: 1px solid transparent; border-radius: 8px; font-size: 0.8rem; line-height: 1.3; text-align: center; cursor: pointer; }
.avatars__item input { position: absolute; inset: 0; opacity: 0; cursor: pointer; }
.avatars__item:hover { background: var(--bg-alt); }
.avatars__item:has(:checked) { background: var(--bg-alt); border-color: var(--accent); font-weight: 600; }
.avatars__item:has(:focus-visible) { outline: 2px solid var(--accent); outline-offset: 2px; }

.tf-steps { list-style: none; margin: 0; padding: 0; display: grid; gap: 1.1rem; }
.tf-steps > li { display: grid; grid-template-columns: 1.75rem minmax(0, 1fr); gap: 0.75rem; align-items: start; }
.tf-steps p { margin-top: 0.2rem; }
.tf-steps__n {
  width: 1.75rem; height: 1.75rem; border-radius: 50%; display: grid; place-items: center;
  font-size: 0.85rem; font-weight: 600; color: var(--accent); border: 1px solid var(--accent);
}
.qr { display: block; width: 180px; height: 180px; margin: 0.6rem 0; padding: 6px; border: 1px solid var(--line); border-radius: 6px; background: #fff; }
.tf-keyrow { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem 0.9rem; }
.tf-keyrow code { font-size: 0.9rem; letter-spacing: 0.05em; word-break: break-all; padding: 0.2rem 0.45rem; border-radius: 4px; background: var(--bg-alt); border: 1px solid var(--line); }
.tf-keyrow .link-switch { display: inline-flex; align-items: center; gap: 0.25rem; }

.tf-confirm { display: grid; gap: 0.75rem; justify-items: start; }
.tf-confirm > p { margin: 0; }
.tf-recovery { width: min(14rem, 100%); font-family: ui-monospace, monospace; }
.link-switch { font: inherit; font-size: 0.85rem; color: var(--text); background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--accent); text-underline-offset: 0.2em; }

.tf-left { display: flex; align-items: center; gap: 0.45rem; margin: 0; color: var(--muted); }
.tf-left.is-low { color: #8a5a1f; }

.codes-box { display: grid; gap: 0.6rem; padding: 1rem; border: 1px dashed var(--accent); border-radius: 8px; background: var(--bg-alt); }
.codes-box p { margin: 0; }
.codes-box__title { display: flex; align-items: center; gap: 0.4rem; font-weight: 600; }
.codes { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(9rem, 1fr)); gap: 0.4rem; font-family: ui-monospace, monospace; }
.codes li { padding: 0.35rem 0.5rem; background: var(--surface); border: 1px solid var(--line); border-radius: 4px; text-align: center; }
</style>
