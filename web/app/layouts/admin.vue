<script setup lang="ts">
// Admin frame, IDE-style: fixed navigation on the left, the page in the middle,
// an inspector panel on the right (hideable), and a status line at the bottom.
import type { AdminMe } from '~/types/admin'
import '~/assets/css/admin.css'
const route = useRoute()
const api = useAdminApi()
const me = useState<AdminMe | null>('admin-me')
const inspector = useInspector()
// The admin wears the same seasonal look as the website, with the same dates and switches.
const { data: site } = useSite()
const { season, accents } = useSeasonAccents(() => site.value?.seasons)
const menuOpen = ref(false)
// Wide screens dock the inspector beside the page and remember the choice.
// Narrower screens show it as a drawer over the page, so it starts closed there. Closed, it's a strip of icons (hidden on phones).
const wide = useMediaQuery('(min-width: 1300px)')
const docked = useLocalStorage('thefit-admin-inspector', true)
const drawer = ref(false)
const panelOpen = computed({
  get: () => (wide.value ? docked.value : drawer.value),
  set: (v: boolean) => { if (wide.value) docked.value = v; else drawer.value = v },
})
onKeyStroke('Escape', () => { drawer.value = false })
const { summary, refresh } = useAdminCounts()
const reporting = ref(false)

const isSystemAdmin = computed(() => {
  const roles = me.value?.roles ?? ['Owner']
  return roles.includes('Owner') || roles.includes('Developer')
})

const roleLabels: Record<string, string> = {
  Owner: 'Chủ phòng tập',
  Developer: 'Người phát triển',
  Staff: 'Quản lý nội dung',
}
const myRoleLabel = computed(() => roleLabels[me.value?.roles?.[0] ?? ''] ?? '')

interface NavItem { to: string, label: string, icon: string, badge?: string, systemOnly?: boolean }
const allGroups: { label: string, items: NavItem[] }[] = [
  {
    label: '',
    items: [
      { to: '/admin', label: 'Tổng quan', icon: 'ph:squares-four-duotone' },
      { to: '/admin/thong-bao', label: 'Thông báo', icon: 'ph:bell-simple-duotone', badge: 'alerts', systemOnly: true },
    ],
  },
  {
    label: 'Nội dung',
    items: [
      { to: '/admin/thong-tin', label: 'Thông tin chung', icon: 'ph:storefront-duotone' },
      { to: '/admin/anh', label: 'Ảnh', icon: 'ph:images-duotone' },
      { to: '/admin/huan-luyen-vien', label: 'Huấn luyện viên', icon: 'ph:user-circle-duotone' },
      { to: '/admin/bang-gia', label: 'Dịch vụ & bảng giá', icon: 'ph:tag-duotone' },
      { to: '/admin/tin-tuc', label: 'Bài đăng & mạng XH', icon: 'ph:share-network-duotone' },
      { to: '/admin/danh-gia', label: 'Đánh giá', icon: 'ph:star-duotone', badge: 'reviews' },
    ],
  },
  { label: 'Lịch', items: [{ to: '/admin/lich-tap', label: 'Lịch tập', icon: 'ph:calendar-dots-duotone' }] },
  {
    label: 'Khách hàng',
    items: [
      { to: '/admin/hop-thu', label: 'Hộp thư', icon: 'ph:tray-duotone', badge: 'inbox' },
      { to: '/admin/bao-cao', label: 'Báo cáo & Xuất file', icon: 'ph:chart-line-up-duotone' },
    ],
  },
  {
    label: 'Hệ thống',
    items: [
      { to: '/admin/email', label: 'Email', icon: 'ph:envelope-simple-duotone', systemOnly: true },
      { to: '/admin/bao-mat', label: 'Bảo mật', icon: 'ph:shield-warning-duotone', systemOnly: true },
      { to: '/admin/tai-khoan', label: 'Tài khoản', icon: 'ph:user-gear-duotone' },
    ],
  },
]

const groups = computed(() =>
  allGroups
    .map(g => ({ ...g, items: g.items.filter(i => !i.systemOnly || isSystemAdmin.value) }))
    .filter(g => g.items.length > 0))

// Each page fills the inspector; start clean on every page.
watch(() => route.path, () => {
  menuOpen.value = false
  drawer.value = false
  inspector.value = { stats: [], selected: null, tips: [] }
})

// Badges: what's waiting. Red = needs action now.
const badge = (key?: string) => {
  const s = summary.value
  if (!s || !key) return null
  if (key === 'alerts') return s.unreadAlerts ? { n: s.unreadAlerts, urgent: s.urgentAlerts > 0, title: `${s.unreadAlerts} thông báo chưa xem` } : null
  if (key === 'inbox') {
    const n = s.newRequests + s.newReports + (s.newInbound ?? 0)
    return n ? { n, urgent: true, title: `${s.newRequests} yêu cầu tư vấn, ${s.newReports} báo lỗi, ${s.newInbound ?? 0} email chờ xem` } : null
  }
  if (key === 'reviews') return s.pendingReviews ? { n: s.pendingReviews, urgent: false, title: `${s.pendingReviews} đánh giá chờ duyệt` } : null
  return null
}
onMounted(refresh)
useIntervalFn(refresh, 60_000)
watch(api.saveCount, refresh)

async function logout() {
  await api.post('auth/logout')
  me.value = null
  await navigateTo('/admin/login')
}

useHead({ title: 'Quản trị · The Fit', meta: [{ name: 'robots', content: 'noindex, nofollow' }] })
</script>

<template>
  <div class="admin" :class="{ 'admin--panel': panelOpen }">
    <PToast position="top-right" />
    <PConfirmDialog />

    <header class="admin__top">
      <button type="button" class="admin__burger" aria-label="Mở menu" @click="menuOpen = !menuOpen">
        <Icon :name="menuOpen ? 'ph:x' : 'ph:list'" />
      </button>
      <span class="admin__brand">
        <span class="admin__logo"><img v-if="site?.logoUrl" :src="site.logoUrl" alt=""><Icon v-else name="ph:barbell-duotone" /><SeasonBadge v-if="accents && season" :theme="accents" :season="season.key" /></span>
        The Fit · Quản trị
      </span>
      <button type="button" class="admin__burger push" aria-label="Bảng thông tin" @click="panelOpen = !panelOpen"><Icon name="ph:sidebar-simple" class="flip" /></button>
    </header>

    <aside class="admin__side" :class="{ 'is-open': menuOpen }">
      <p class="admin__brand admin__brand--side">
        <span class="admin__logo"><img v-if="site?.logoUrl" :src="site.logoUrl" alt=""><Icon v-else name="ph:barbell-duotone" /><SeasonBadge v-if="accents && season" :theme="accents" :season="season.key" /></span>
        The Fit · Quản trị
      </p>
      <nav>
        <template v-for="g in groups" :key="g.label">
          <p v-if="g.label" class="admin__group">{{ g.label }}</p>
          <NuxtLink v-for="item in g.items" :key="item.to" :to="item.to" class="admin__link" :class="{ 'is-active': route.path === item.to }">
            <Icon :name="item.icon" /> <span>{{ item.label }}</span>
            <span v-if="badge(item.badge)" class="admin__badge" :class="{ 'admin__badge--calm': !badge(item.badge)!.urgent }" :title="badge(item.badge)!.title">{{ badge(item.badge)!.n }}</span>
          </NuxtLink>
        </template>
      </nav>
      <div class="admin__account">
        <NuxtLink v-if="me" to="/admin/tai-khoan" class="admin__who" title="Đổi tên, ảnh đại diện, mật khẩu">
          <UserAvatar :avatar="me.avatar" />
          <div class="admin__who-text">
            <strong>{{ me.name || me.email }}</strong>
            <small v-if="myRoleLabel">{{ myRoleLabel }}</small>
          </div>
        </NuxtLink>
        <a href="/" target="_blank" class="admin__link"><Icon name="ph:arrow-square-out" /> Xem trang web</a>
        <button type="button" class="admin__link" @click="logout"><Icon name="ph:sign-out" /> Đăng xuất</button>
      </div>
    </aside>

    <div class="admin__content">
      <main class="admin__main">
        <slot />
      </main>
      <div v-if="drawer && !wide" class="admin__scrim" @click="drawer = false" />
      <AdminInspector v-model="panelOpen" class="admin__insp" />
    </div>

    <footer class="admin__status">
      <span><Icon name="ph:check-circle-duotone" /> {{ api.savedAt.value ? `Đã lưu lúc ${api.savedAt.value}` : 'Chưa có thay đổi trong phiên này' }}</span>
      <span class="muted">Thay đổi hiện lên trang web ngay sau khi lưu.</span>
      <button type="button" class="admin__report" @click="reporting = true"><Icon name="ph:bug-beetle-duotone" /> Báo lỗi</button>
    </footer>
    <AdminReportDialog v-model="reporting" />
  </div>
</template>

<style scoped>
.admin { --side: 15rem; --insp: 21rem; --strip: 3.25rem; --status: 2rem; min-height: 100vh; background: var(--bg); font-size: 0.95rem; }
.admin__top { display: none; }
.flip { transform: scaleX(-1); }

/* Fixed full-height navigation: never ends partway down the page. */
.admin__side {
  position: fixed; z-index: 30; top: 0; left: 0; bottom: var(--status); width: var(--side); overflow-y: auto; scrollbar-width: thin;
  display: flex; flex-direction: column; gap: 0.15rem; padding: 1rem 0.75rem;
  background: var(--surface); border-right: 1px solid var(--line);
}
.admin__brand { display: flex; align-items: center; gap: 0.7rem; font-weight: 600; letter-spacing: 0.03em; white-space: nowrap; }
.admin__logo { position: relative; flex-shrink: 0; display: grid; place-items: center; width: 2rem; height: 2rem; }
.admin__logo img { width: 100%; height: 100%; border-radius: 50%; box-shadow: 0 0 0 1px var(--accent); }
/* Room for the flag it waves on 30/4 and 2/9. */
:global(.admin__logo:has(.badge--waving)) { margin-left: 0.45rem; }
.admin__brand--side { padding: 0.5rem 0.6rem 1rem; border-bottom: 1px solid var(--line); margin-bottom: 0.25rem; }
.admin__group { font-size: 0.7rem; letter-spacing: 0.1em; text-transform: uppercase; color: var(--muted); padding: 0.9rem 0.6rem 0.3rem; }
.admin__link {
  display: flex; align-items: center; gap: 0.6rem; width: 100%;
  padding: 0.5rem 0.6rem; border-radius: 6px; text-decoration: none; color: var(--text);
  font: inherit; background: none; border: 0; cursor: pointer; text-align: left;
}
.admin__link:hover { background: var(--bg-alt); }
.admin__link.is-active { background: var(--bg-alt); box-shadow: 3px 0 0 var(--season, var(--accent)) inset; font-weight: 600; }
.admin__badge--calm { background: var(--accent) !important; }
.admin__report { font: inherit; display: inline-flex; align-items: center; gap: 0.3rem; background: none; border: 0; color: var(--text); cursor: pointer; padding: 0.15rem 0.4rem; border-radius: 4px; }
.admin__report:hover { background: var(--surface); }
.admin__badge { margin-left: auto; min-width: 1.3rem; padding: 0 0.35rem; border-radius: 999px; background: #c0392b; color: #fff; font-size: 0.72rem; text-align: center; line-height: 1.3rem; }
.admin__account { margin-top: auto; padding-top: 0.75rem; border-top: 1px solid var(--line); display: grid; gap: 0.1rem; }
.admin__who { display: flex; align-items: center; gap: 0.55rem; padding: 0.45rem 0.6rem; border-radius: 6px; color: var(--text); font-size: 0.85rem; text-decoration: none; }
.admin__who:hover { background: var(--bg-alt); }
.admin__who-text { display: grid; line-height: 1.25; min-width: 0; }
.admin__who-text strong { font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.admin__who-text small { font-size: 0.72rem; color: var(--muted); }

.admin__content { margin: 0 var(--strip) 0 var(--side); transition: margin-right 0.22s ease; display: grid; grid-template-columns: minmax(0, 1fr); min-height: calc(100vh - var(--status)); padding-bottom: var(--status); }
.admin__main { position: relative; padding: 1.5rem clamp(1rem, 3vw, 2.5rem) 3rem; min-width: 0; }
.admin__insp { position: fixed; top: 0; right: 0; bottom: var(--status); width: var(--strip); z-index: 20; transition: width 0.22s ease; }
.admin--panel .admin__insp { width: var(--insp); }
.admin__scrim { position: fixed; inset: 0; z-index: 19; background: rgb(0 0 0 / 0.4); }
@media (prefers-reduced-motion: reduce) { .admin__content, .admin__insp { transition: none; } }

.admin__status {
  position: fixed; z-index: 35; left: 0; right: 0; bottom: 0; height: var(--status);
  display: flex; align-items: center; justify-content: space-between; gap: 1rem; padding: 0 1rem; font-size: 0.8rem;
  background: var(--bg-alt); border-top: 1px solid var(--line);
}
.admin__status span { display: inline-flex; align-items: center; gap: 0.35rem; }

/* Wide screens: the inspector docks beside the page. */
@media (min-width: 1300px) {
  .admin--panel .admin__content { margin-right: var(--insp); }
}
/* Narrower: the inspector floats over the page as a drawer. */
@media (max-width: 1299px) {
  .admin--panel .admin__insp { box-shadow: -16px 0 40px -20px rgb(0 0 0 / 0.5); }
}
@media (max-width: 899px) {
  .admin__top {
    position: sticky; top: 0; z-index: 40; display: flex; align-items: center; gap: 0.75rem;
    padding: 0.85rem 1rem 0.6rem; background: var(--surface); border-bottom: 1px solid var(--line);
  }
  .admin__top .admin__logo { width: 1.75rem; height: 1.75rem; }
  .admin__burger { font-size: 1.3rem; background: none; border: 0; color: var(--text); cursor: pointer; display: grid; }
  .push { margin-left: auto; }
  .admin__side { top: 3.2rem; transform: translateX(-100%); transition: transform 0.2s ease; box-shadow: 10px 0 30px -15px rgb(0 0 0 / 0.5); }
  .admin__side.is-open { transform: none; }
  .admin__brand--side { display: none; }
  .admin__content { margin: 0; }
  .admin__insp { top: 3.2rem; }
  .admin--panel .admin__insp { width: min(var(--insp), 90vw); }
  .admin:not(.admin--panel) .admin__insp { display: none; }
  .admin__status span.muted { display: none; }
}
</style>
