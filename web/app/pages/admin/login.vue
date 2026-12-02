<script setup lang="ts">
definePageMeta({ layout: false, i18n: false })
useHead({ title: 'Đăng nhập · The Fit', meta: [{ name: 'robots', content: 'noindex, nofollow' }] })

const route = useRoute()
const api = useAdminApi()
const me = useState<unknown>('admin-me', () => null)

const email = ref('')
const password = ref('')
const remember = ref(true)
const code = ref('')
const recoveryCode = ref('')
const useRecovery = ref(false)
const needsCode = ref(false)
const busy = ref(false)
const error = ref('')

async function submit() {
  error.value = ''
  busy.value = true
  try {
    const result = await api.post<{ requiresTwoFactor: boolean }>('auth/login', {
      email: email.value, password: password.value, remember: remember.value,
      code: needsCode.value && !useRecovery.value ? code.value : null,
      recoveryCode: needsCode.value && useRecovery.value ? recoveryCode.value : null,
    }, true)
    if (result.requiresTwoFactor) {
      needsCode.value = true
      return
    }
    me.value = null
    const next = typeof route.query.next === 'string' && route.query.next.startsWith('/admin') ? route.query.next : '/admin'
    await navigateTo(next)
  }
  catch (e) {
    error.value = api.problemText(e)
    if (needsCode.value) code.value = recoveryCode.value = ''
  }
  finally {
    busy.value = false
  }
}

// The 6th digit sends the code, like most apps; switching between app code and recovery code starts clean.
watch(code, (c) => { if (needsCode.value && !useRecovery.value && c.length === 6 && !busy.value) submit() })
watch(useRecovery, () => { error.value = ''; code.value = recoveryCode.value = ''; focusCode() })
// Put the cursor in the first code box when the step opens and after a wrong code, ready to type.
function focusCode() {
  nextTick(() => document.querySelector<HTMLInputElement>('.login .p-inputotp input, .login .login__recovery input, .login input.login__recovery')?.focus())
}
watch([needsCode, error], ([need]) => { if (need) focusCode() })
function back() {
  needsCode.value = false
  useRecovery.value = false
  error.value = ''
  code.value = recoveryCode.value = ''
}
</script>

<template>
  <div class="login">
    <PToast />
    <form class="login__card" @submit.prevent="submit">
      <p class="login__brand"><Icon name="ph:barbell-duotone" /> The Fit · Quản trị</p>
      <h1>Đăng nhập</h1>

      <template v-if="!needsCode">
        <AdminField label="Email">
          <PInputText v-model="email" type="email" autocomplete="username" required fluid autofocus />
        </AdminField>
        <AdminField label="Mật khẩu">
          <PPassword v-model="password" :feedback="false" toggle-mask autocomplete="current-password" required fluid />
        </AdminField>
        <label class="login__check"><PCheckbox v-model="remember" binary /> Ghi nhớ trên máy này</label>
      </template>

      <template v-else>
        <p class="login__step"><Icon name="ph:shield-check-duotone" /> Xác minh 2 bước</p>
        <p class="muted">Mở ứng dụng xác thực trên điện thoại (Google Authenticator, Microsoft Authenticator…) và nhập mã 6 số đang hiện cho <strong>The Fit Admin</strong>.</p>
        <AdminField v-if="!useRecovery" label="Mã 6 số">
          <PInputOtp v-model="code" :length="6" integer-only />
        </AdminField>
        <AdminField v-else label="Mã khôi phục" hint="Một trong 8 mã bạn đã lưu khi bật Xác minh 2 bước. Mỗi mã dùng được một lần.">
          <PInputText v-model="recoveryCode" class="login__recovery" autocomplete="one-time-code" placeholder="xxxxx-xxxxx" fluid />
        </AdminField>
        <div class="login__links">
          <button type="button" class="login__switch" @click="useRecovery = !useRecovery">
            {{ useRecovery ? 'Dùng mã 6 số từ ứng dụng' : 'Mất điện thoại? Dùng mã khôi phục' }}
          </button>
          <button type="button" class="login__switch" @click="back">Quay lại</button>
        </div>
      </template>

      <PMessage v-if="error" severity="error" :closable="false">{{ error }}</PMessage>
      <PButton type="submit" :label="needsCode ? 'Xác nhận' : 'Đăng nhập'" :loading="busy" fluid />
    </form>
  </div>
</template>

<style scoped>
.login { min-height: 100vh; display: grid; place-items: center; padding: 1rem; background: radial-gradient(80% 50% at 50% 0, var(--glow), transparent 70%), var(--bg); }
.login__card {
  width: min(24rem, 100%); display: grid; gap: 1rem; padding: 2rem 1.75rem;
  background: var(--surface); border: 1px solid var(--line); border-top: 3px solid var(--accent); border-radius: 4px 4px 10px 10px; box-shadow: var(--shadow);
}
.login__brand { display: flex; align-items: center; gap: 0.4rem; color: var(--accent); font-size: 0.8rem; letter-spacing: 0.1em; text-transform: uppercase; }
.login h1 { font-size: 1.6rem; }
.login__check { display: flex; align-items: center; gap: 0.5rem; font-size: 0.9rem; }
.login__step { display: flex; align-items: center; gap: 0.4rem; font-weight: 600; }
.login__links { display: flex; flex-wrap: wrap; justify-content: space-between; gap: 0.5rem 1rem; }
.login__switch { justify-self: start; font: inherit; font-size: 0.85rem; color: var(--text); background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--accent); }
</style>
