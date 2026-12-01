<script setup lang="ts">
import QRCode from 'qrcode'
import { useToast } from 'primevue/usetoast'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const toast = useToast()
const me = useState<{ email: string, name: string, twoFactorEnabled: boolean } | null>('admin-me')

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
    toast.add({ severity: 'success', summary: 'Đã đổi mật khẩu', life: 3000 })
  }
  finally { pwBusy.value = false }
}

// ── Two-factor (authenticator app) ──
const tf = ref<{ enabled: boolean, sharedKey: string | null, authenticatorUri: string | null }>()
const qr = ref('')
const code = ref('')
const recovery = ref<string[]>([])
async function loadTwoFactor() {
  tf.value = await api.get('auth/2fa')
  qr.value = tf.value?.authenticatorUri ? await QRCode.toDataURL(tf.value.authenticatorUri, { margin: 1, width: 200 }) : ''
}
onMounted(loadTwoFactor)

const inspector = useInspector()
watchEffect(() => {
  inspector.value = {
    stats: [{ label: 'Xác minh 2 bước', value: tf.value?.enabled ? 1 : 0, total: 1 }],
    selected: null,
    tips: [
      'Mật khẩu nên dài (từ 12 ký tự), không dùng lại ở nơi khác.',
      'Sai mật khẩu 5 lần liên tiếp sẽ khoá đăng nhập 15 phút.',
      'Cất mã khôi phục ở nơi an toàn; mỗi mã chỉ dùng được một lần.',
    ],
  }
})

async function enable() {
  const result = await api.post<{ recoveryCodes: string[] }>('auth/2fa/enable', { code: code.value })
  recovery.value = result.recoveryCodes
  code.value = ''
  if (me.value) me.value.twoFactorEnabled = true
  await loadTwoFactor()
}
async function disable() {
  await api.post('auth/2fa/disable', { code: code.value })
  code.value = ''
  recovery.value = []
  if (me.value) me.value.twoFactorEnabled = false
  await loadTwoFactor()
}
const groupedKey = computed(() => tf.value?.sharedKey?.toLowerCase().match(/.{1,4}/g)?.join(' ') ?? '')
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Tài khoản</h1>
        <p class="muted">Đăng nhập bằng <strong>{{ me?.email }}</strong>.</p>
      </div>
    </header>

    <section class="panel">
      <h2><Icon name="ph:password-duotone" /> Đổi mật khẩu</h2>
      <form class="form-grid form-grid--2" @submit.prevent="changePassword">
        <AdminField label="Mật khẩu hiện tại" class="span-all"><PPassword v-model="current" :feedback="false" toggle-mask autocomplete="current-password" fluid /></AdminField>
        <AdminField label="Mật khẩu mới" hint="Ít nhất 10 ký tự, có chữ hoa, chữ thường và số."><PPassword v-model="next" toggle-mask autocomplete="new-password" fluid /></AdminField>
        <AdminField label="Nhập lại mật khẩu mới"><PPassword v-model="repeat" :feedback="false" toggle-mask autocomplete="new-password" fluid /></AdminField>
        <div class="page__actions span-all"><PButton type="submit" label="Đổi mật khẩu" :loading="pwBusy" /></div>
      </form>
    </section>

    <section v-if="tf" class="panel">
      <h2><Icon name="ph:shield-check-duotone" /> Xác thực 2 bước</h2>

      <template v-if="recovery.length">
        <PMessage severity="warn" :closable="false">
          Lưu các mã khôi phục này ở nơi an toàn (in ra hoặc chụp lại). Mỗi mã dùng được một lần nếu mất điện thoại.
        </PMessage>
        <ul class="codes"><li v-for="c in recovery" :key="c">{{ c }}</li></ul>
      </template>

      <template v-if="tf.enabled">
        <p><span class="chip">Đang bật</span> Mỗi lần đăng nhập cần thêm mã 6 số từ ứng dụng xác thực.</p>
        <form class="tf-form" @submit.prevent="disable">
          <AdminField label="Nhập mã hiện tại để tắt"><PInputOtp v-model="code" :length="6" integer-only /></AdminField>
          <PButton type="submit" label="Tắt xác thực 2 bước" severity="danger" outlined :disabled="code.length < 6" />
        </form>
      </template>

      <template v-else>
        <p class="muted">Nên bật: kể cả khi lộ mật khẩu, người khác vẫn không đăng nhập được nếu không có điện thoại của bạn.</p>
        <ol class="steps">
          <li>Cài một ứng dụng xác thực trên điện thoại: <strong>Google Authenticator</strong> hoặc <strong>Microsoft Authenticator</strong> (dễ dùng nhất), hay bất kỳ ứng dụng nào hỗ trợ mã TOTP như Aegis, Proton Pass, 1Password.</li>
          <li>
            Quét mã QR này trong ứng dụng:
            <img v-if="qr" :src="qr" alt="Mã QR xác thực" class="qr">
            <span class="muted">Không quét được? Nhập mã: <code>{{ groupedKey }}</code></span>
          </li>
          <li>Nhập mã 6 số ứng dụng hiện ra:</li>
        </ol>
        <form class="tf-form" @submit.prevent="enable">
          <PInputOtp v-model="code" :length="6" integer-only />
          <PButton type="submit" label="Bật xác thực 2 bước" :disabled="code.length < 6" />
        </form>
      </template>
    </section>
  </div>
</template>

<style scoped>
.steps { display: grid; gap: 0.75rem; margin: 0; padding-left: 1.25rem; }
.steps li { line-height: 1.6; }
.qr { display: block; width: 200px; height: 200px; margin: 0.5rem 0; border: 1px solid var(--line); border-radius: 6px; background: #fff; }
code { font-size: 0.9rem; letter-spacing: 0.05em; }
.tf-form { display: flex; flex-wrap: wrap; align-items: end; gap: 1rem; }
.codes { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: repeat(auto-fill, minmax(9rem, 1fr)); gap: 0.4rem; font-family: ui-monospace, monospace; }
.codes li { padding: 0.35rem 0.5rem; background: var(--bg-alt); border-radius: 4px; }
</style>
