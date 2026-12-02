<script setup lang="ts">
import type { AdminAlert, AlertLevel } from '~/types/admin'

// Notifications: what happened, what to do, and technical details folded away for the developer.
// Repeats within an hour are grouped ("× 12"), so a bot attack is one line, not a flood.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const { refresh } = useAdminCounts()
const alerts = ref<AdminAlert[]>([])
const filter = ref<'all' | 'unread' | AlertLevel>('unread')
const loading = ref(true)

async function load() {
  loading.value = true
  try { alerts.value = await api.get<AdminAlert[]>('alerts') }
  finally { loading.value = false }
}
onMounted(load)

const levels: Record<AlertLevel, { label: string, icon: string }> = {
  Critical: { label: 'Cần xử lý', icon: 'ph:warning-octagon-duotone' },
  Warning: { label: 'Nên xem', icon: 'ph:warning-duotone' },
  Info: { label: 'Để biết', icon: 'ph:info-duotone' },
}
// Where to go to act on each kind.
const actions: Record<string, { to: string, label: string }> = {
  'new-request': { to: '/admin/hop-thu', label: 'Mở Hộp thư' },
  'new-report': { to: '/admin/hop-thu?tab=bao-loi', label: 'Xem báo lỗi' },
  'new-review': { to: '/admin/danh-gia', label: 'Duyệt đánh giá' },
  'login-failed': { to: '/admin/tai-khoan', label: 'Bật xác minh 2 bước' },
  'login-locked': { to: '/admin/tai-khoan', label: 'Đổi mật khẩu' },
  'login-ok': { to: '/admin/tai-khoan', label: 'Tài khoản' },
  'login-code-failed': { to: '/admin/tai-khoan', label: 'Đổi mật khẩu' },
  '2fa-off': { to: '/admin/tai-khoan', label: 'Bật lại xác minh 2 bước' },
  'password-reset': { to: '/admin/tai-khoan', label: 'Đổi mật khẩu' },
}

const shown = computed(() => alerts.value.filter(a =>
  filter.value === 'all' ? true : filter.value === 'unread' ? !a.isRead : a.level === filter.value))
const unread = computed(() => alerts.value.filter(a => !a.isRead).length)
const when = (iso: string) => new Date(iso).toLocaleString('vi-VN', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: '2-digit' })

async function markRead(ids: number[]) {
  await api.post('alerts/read', ids)
  alerts.value = alerts.value.map(a => (ids.length === 0 || ids.includes(a.id) ? { ...a, isRead: true } : a))
  refresh()
}

const inspector = useInspector()
watchEffect(() => {
  const a = alerts.value
  inspector.value = {
    stats: [
      { label: 'Đã xem', value: a.filter(x => x.isRead).length, total: a.length },
      { label: 'Không có việc gấp', value: a.filter(x => !(x.level === 'Critical' && !x.isRead)).length, total: a.length },
    ],
    selected: null,
    tips: [
      '"Cần xử lý" (đỏ) cũng được gửi email cho người phát triển.',
      'Thấy "Có người vừa đăng nhập" mà không phải bạn: đổi mật khẩu ngay.',
      'Tin rác bị chặn tự động; mục này chỉ để bạn biết hệ thống đang hoạt động.',
    ],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Thông báo</h1>
        <p class="muted">Những việc bạn cần biết: khách mới, đăng nhập lạ, tin rác bị chặn, lỗi máy chủ. Thông báo đã xem tự xoá sau 60 ngày.</p>
      </div>
      <div class="page__actions">
        <PButton label="Đánh dấu đã xem hết" severity="secondary" outlined :disabled="!unread" @click="markRead([])"><template #icon><Icon name="ph:checks" /></template></PButton>
      </div>
    </header>

    <div class="tabbar" role="tablist">
      <button type="button" role="tab" :aria-selected="filter === 'unread'" @click="filter = 'unread'">Chưa xem <span class="chip">{{ unread }}</span></button>
      <button v-for="(l, key) in levels" :key="key" type="button" role="tab" :aria-selected="filter === key" @click="filter = key">
        <Icon :name="l.icon" :class="`lv-${key}`" /> {{ l.label }}
      </button>
      <button type="button" role="tab" :aria-selected="filter === 'all'" @click="filter = 'all'">Tất cả</button>
    </div>

    <section class="panel">
      <AdminEmpty v-if="!loading && !shown.length" tone="good" icon="ph:check-circle-duotone" title="Không có gì cần chú ý" text="Đăng nhập lạ, khách gửi quá nhiều hay lỗi máy chủ sẽ hiện ở đây." />
      <ul class="alerts">
        <li v-for="a in shown" :key="a.id" class="alert" :class="[`alert--${a.level}`, { 'is-read': a.isRead }]">
          <Icon :name="levels[a.level].icon" class="alert__icon" :class="`lv-${a.level}`" />
          <div class="alert__body">
            <p class="alert__title">
              {{ a.title }}
              <span v-if="a.count > 1" class="chip" :title="`${a.count} lần, từ ${when(a.firstAt)}`">× {{ a.count }}</span>
            </p>
            <p v-if="a.advice" class="alert__advice">{{ a.advice }}</p>
            <p class="alert__meta muted">
              {{ when(a.lastAt) }}
              <NuxtLink v-if="actions[a.kind]" :to="actions[a.kind]!.to">{{ actions[a.kind]!.label }} →</NuxtLink>
            </p>
            <details v-if="a.technical" class="alert__tech">
              <summary>Chi tiết kỹ thuật (cho người sửa lỗi)</summary>
              <pre>{{ a.technical }}</pre>
            </details>
          </div>
          <PButton v-if="!a.isRead" v-tooltip.left="'Đánh dấu đã xem'" severity="secondary" text aria-label="Đánh dấu đã xem" @click="markRead([a.id])"><Icon name="ph:check" /></PButton>
        </li>
      </ul>
    </section>
  </div>
</template>

<style scoped>
.alerts { list-style: none; margin: 0; padding: 0; }
.alert { display: flex; gap: 0.85rem; align-items: flex-start; padding: 0.9rem 0.5rem; border-bottom: 1px solid var(--line); }
.alert:last-child { border-bottom: 0; }
.alert--Critical:not(.is-read) { background: color-mix(in srgb, #c0392b 6%, transparent); box-shadow: 3px 0 0 #c0392b inset; }
.alert.is-read { opacity: 0.62; }
.alert__icon { font-size: 1.5rem; margin-top: 0.1rem; }
.lv-Critical { color: #c0392b; }
.lv-Warning { color: #b7791f; }
.lv-Info { color: var(--accent); }
.alert__body { flex: 1; min-width: 0; display: grid; gap: 0.25rem; }
.alert__title { font-weight: 600; display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
.alert__advice { font-size: 0.92rem; }
.alert__meta { font-size: 0.82rem; display: flex; gap: 1rem; }
.alert__tech { font-size: 0.8rem; color: var(--muted); }
.alert__tech summary { cursor: pointer; }
.alert__tech pre { white-space: pre-wrap; word-break: break-all; margin: 0.4rem 0 0; padding: 0.6rem; background: var(--bg-alt); border-radius: 6px; font-size: 0.78rem; }
</style>
