<script setup lang="ts">
import '~/assets/css/admin-login.css'

// "Quên mật khẩu?": asks for the email first; the link in that email opens this same page to set the new password.
definePageMeta({ layout: false, i18n: false })
useHead({ title: 'Đặt lại mật khẩu · The Fit', meta: [{ name: 'robots', content: 'noindex, nofollow' }] })

const api = useAdminApi()
const step = ref<'ask' | 'sent' | 'new' | 'done'>('ask')
const busy = ref(false)
const error = ref('')
const badLink = ref(false)

const email = ref('')
const link = ref({ user: '', token: '' })
const next = ref('')
const repeat = ref('')

// The link carries its token after the "#", which browsers never send to a server. Taken out of the address bar at once,
// so it doesn't stay in the history or in a screenshot.
onMounted(() => {
  const h = new URLSearchParams(location.hash.slice(1))
  const user = h.get('u'), token = h.get('t')
  if (!user || !token) return
  link.value = { user, token }
  step.value = 'new'
  history.replaceState(history.state, '', location.pathname)
})

async function run(work: () => Promise<unknown>, then: typeof step.value) {
  error.value = ''
  busy.value = true
  try {
    await work()
    step.value = then
  }
  catch (e) {
    const err = e as { statusCode?: number, data?: { errors?: Record<string, string[]> } }
    badLink.value = !!err.data?.errors?.link
    error.value = err.statusCode === 400 ? explain(e).detail : api.problemText(e)
  }
  finally { busy.value = false }
}

const ask = () => run(() => api.post('auth/forgot', { email: email.value }, true), 'sent')
function save() {
  if (next.value !== repeat.value) {
    error.value = 'Hai mật khẩu mới không khớp.'
    return
  }
  return run(() => api.post('auth/reset', { ...link.value, password: next.value }, true), 'done')
}
function again() {
  error.value = ''
  badLink.value = false
  step.value = 'ask'
}
</script>

<template>
  <div class="login">
    <PToast />
    <form class="login__card" @submit.prevent="step === 'new' ? save() : ask()">
      <p class="login__brand"><Icon name="ph:barbell-duotone" /> The Fit · Quản trị</p>

      <template v-if="step === 'ask'">
        <h1>Quên mật khẩu</h1>
        <p class="muted">Nhập email đăng nhập. Chúng tôi gửi một link để bạn đặt mật khẩu mới.</p>
        <AdminField label="Email đăng nhập">
          <PInputText v-model="email" type="email" autocomplete="username" required fluid autofocus />
        </AdminField>
        <PMessage v-if="error" severity="error" :closable="false">{{ error }}</PMessage>
        <PButton type="submit" label="Gửi link" :loading="busy" fluid />
      </template>

      <template v-else-if="step === 'sent'">
        <h1>Kiểm tra email</h1>
        <p>Nếu <strong>{{ email }}</strong> có tài khoản quản trị, link đặt lại mật khẩu đang được gửi tới email khôi phục của tài khoản đó. Link dùng được trong 1 giờ.</p>
        <div class="muted login__help">
          <p>Chưa thấy email?</p>
          <ul>
            <li>Đợi vài phút và xem cả mục Spam (Thư rác).</li>
            <li>Nhờ Chủ phòng tập đặt mật khẩu mới cho bạn ở trang Bảo mật.</li>
            <li>Bạn là chủ phòng tập? Nhắn người làm web để mở lại tài khoản.</li>
          </ul>
        </div>
        <button type="button" class="login__switch" @click="again">Gửi lại hoặc dùng email khác</button>
      </template>

      <template v-else-if="step === 'new'">
        <h1>Đặt mật khẩu mới</h1>
        <template v-if="!badLink">
          <AdminField label="Mật khẩu mới" hint="Ít nhất 10 ký tự, có chữ hoa, chữ thường và số.">
            <PPassword v-model="next" toggle-mask autocomplete="new-password" required fluid />
          </AdminField>
          <AdminField label="Nhập lại mật khẩu mới">
            <PPassword v-model="repeat" :feedback="false" toggle-mask autocomplete="new-password" required fluid />
          </AdminField>
        </template>
        <PMessage v-if="error" severity="error" :closable="false">{{ error }}</PMessage>
        <PButton v-if="badLink" type="button" label="Gửi link mới" fluid @click="again" />
        <PButton v-else type="submit" label="Lưu mật khẩu mới" :loading="busy" :disabled="!next || !repeat" fluid />
      </template>

      <template v-else>
        <h1>Đã đổi mật khẩu</h1>
        <p>Mọi thiết bị đang đăng nhập sẽ tự đăng xuất. Hãy đăng nhập lại bằng mật khẩu mới. Nếu bạn đã bật xác minh 2 bước, vẫn cần mã 6 số như thường.</p>
      </template>

      <NuxtLink to="/admin/login" class="login__switch">{{ step === 'done' ? 'Đăng nhập' : 'Quay lại đăng nhập' }}</NuxtLink>
    </form>
  </div>
</template>

<style scoped>
.login__help { display: grid; gap: 0.3rem; font-size: 0.9rem; }
.login__help ul { margin: 0; padding-left: 1.1rem; display: grid; gap: 0.25rem; }
</style>
