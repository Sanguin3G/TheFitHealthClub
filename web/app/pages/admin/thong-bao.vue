<script setup lang="ts">
import type { AdminAlert, AlertLevel } from '~/types/admin'

// Notifications: strictly urgent security or system issues. Routine logins live in Bảo mật.
// Repeats within 24 hours are grouped ("× 12"), so bursts show as one row instead of flooding.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const { refresh } = useAdminCounts()
const alerts = ref<AdminAlert[]>([])
const filter = ref<'unread' | 'critical' | 'all'>('unread')
const loading = ref(true)

async function load() {
  loading.value = true
  try { alerts.value = await api.get<AdminAlert[]>('alerts') }
  finally { loading.value = false }
}
onMounted(load)

const levels: Record<AlertLevel, { label: string, icon: string }> = {
  Critical: { label: 'Khẩn cấp', icon: 'ph:warning-octagon-duotone' },
  Warning: { label: 'Cảnh báo', icon: 'ph:warning-duotone' },
  Info: { label: 'Cảnh báo', icon: 'ph:warning-duotone' },
}

const isSecurityKind = (kind: string) =>
  kind.startsWith('login-') || kind === '2fa-off' || kind === 'password-reset' || kind === 'rate-limited' || kind === 'account-changed'

const actions: Record<string, { to: string, label: string }> = {
  'login-failed': { to: '/admin/bao-mat', label: 'Xem trang Bảo mật' },
  'login-new-device': { to: '/admin/bao-mat', label: 'Xem lịch sử đăng nhập' },
  'account-changed': { to: '/admin/bao-mat', label: 'Xem danh sách tài khoản' },
  'login-locked': { to: '/admin/bao-mat', label: 'Mở khóa ở Bảo mật' },
  'login-code-failed': { to: '/admin/tai-khoan', label: 'Đổi mật khẩu ngay' },
  '2fa-off': { to: '/admin/tai-khoan', label: 'Bật lại xác minh 2 bước' },
  'password-reset': { to: '/admin/tai-khoan', label: 'Đổi mật khẩu' },
  'rate-limited': { to: '/admin/bao-mat', label: 'Xem tình hình chống spam' },
  'inbound-failed': { to: '/admin/hop-thu?tab=email', label: 'Mở Hộp thư → Email' },
  'inbound-fetch': { to: '/admin/email', label: 'Xem trang Email' },
}

const shown = computed(() => alerts.value.filter(a =>
  filter.value === 'all' ? true : filter.value === 'critical' ? a.level === 'Critical' : !a.isRead))
const unread = computed(() => alerts.value.filter(a => !a.isRead).length)
const criticalCount = computed(() => alerts.value.filter(a => a.level === 'Critical').length)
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
      { label: 'Chưa xem', value: a.filter(x => !x.isRead).length, total: Math.max(a.length, 1) },
      { label: 'Khẩn cấp chưa xem', value: a.filter(x => x.level === 'Critical' && !x.isRead).length, total: Math.max(a.filter(x => x.level === 'Critical').length, 1) },
    ],
    selected: null,
    tips: [
      'Chỉ báo việc khẩn cấp: sai mật khẩu nhiều lần, tắt 2 bước, lỗi máy chủ hoặc lỗi chuyển tiếp email.',
      'Đăng nhập bình thường chỉ ghi ở trang Bảo mật; riêng đăng nhập từ máy mới hiện ở đây để bạn kiểm tra.',
      'Nhiều lần lặp trong 24 giờ tự gộp thành một dòng (ví dụ × 5).',
    ],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>Thông báo</h1>
        <p class="muted">Chỉ hiện cảnh báo bảo mật hoặc sự cố cần xử lý. Lịch sử đăng nhập bình thường xem ở <NuxtLink to="/admin/bao-mat">Bảo mật</NuxtLink>. Thông báo đã xem tự xóa sau 60 ngày.</p>
      </div>
      <div class="page__actions">
        <PButton label="Đánh dấu đã xem hết" severity="secondary" outlined :disabled="!unread" @click="markRead([])"><template #icon><Icon name="ph:checks" /></template></PButton>
      </div>
    </header>

    <div class="tabbar" role="tablist">
      <button type="button" role="tab" :aria-selected="filter === 'unread'" @click="filter = 'unread'">
        Chưa xem <span v-if="unread" class="chip">{{ unread }}</span>
      </button>
      <button type="button" role="tab" :aria-selected="filter === 'critical'" @click="filter = 'critical'">
        <Icon name="ph:warning-octagon-duotone" class="lv-Critical" /> Khẩn cấp <span v-if="criticalCount" class="chip">{{ criticalCount }}</span>
      </button>
      <button type="button" role="tab" :aria-selected="filter === 'all'" @click="filter = 'all'">Tất cả</button>
    </div>

    <section class="panel">
      <AdminEmpty
        v-if="!loading && !shown.length"
        tone="good"
        icon="ph:check-circle-duotone"
        title="Hệ thống bình thường"
        text="Không có cảnh báo bảo mật hay lỗi kỹ thuật nào cần xử lý. Lịch sử đăng nhập xem ở trang Bảo mật."
      />
      <ul class="alerts">
        <li v-for="a in shown" :key="a.id" class="alert" :class="[`alert--${a.level}`, { 'is-read': a.isRead }]">
          <Icon :name="levels[a.level].icon" class="alert__icon" :class="`lv-${a.level}`" />
          <div class="alert__body">
            <p class="alert__title">
              {{ a.title }}
              <span class="chip" :class="isSecurityKind(a.kind) ? 'chip--sec' : ''">{{ isSecurityKind(a.kind) ? 'Bảo mật' : 'Hệ thống' }}</span>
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
.alert__icon { font-size: 1.5rem; margin-top: 0.1rem; flex-shrink: 0; }
.lv-Critical { color: #c0392b; }
.lv-Warning, .lv-Info { color: #b7791f; }
.alert__body { flex: 1; min-width: 0; display: grid; gap: 0.25rem; }
.alert__title { font-weight: 600; display: flex; align-items: center; gap: 0.5rem; flex-wrap: wrap; }
.chip--sec { background: color-mix(in srgb, var(--accent) 14%, var(--bg-alt)); color: var(--text); }
.alert__advice { font-size: 0.92rem; }
.alert__meta { font-size: 0.82rem; display: flex; flex-wrap: wrap; gap: 0.5rem 1rem; }
.alert__tech { font-size: 0.8rem; color: var(--muted); }
.alert__tech summary { cursor: pointer; }
.alert__tech pre { white-space: pre-wrap; word-break: break-all; margin: 0.4rem 0 0; padding: 0.6rem; background: var(--bg-alt); border-radius: 6px; font-size: 0.78rem; }
</style>
