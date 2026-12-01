<script setup lang="ts">
// Admin frame: sidebar on desktop, top bar + drawer on phones, status line at the bottom.
import '~/assets/css/admin.css'
const route = useRoute()
const api = useAdminApi()
const me = useState<{ email: string, name: string } | null>('admin-me')
const menuOpen = ref(false)

const nav = [
  { to: '/admin', label: 'Tổng quan', icon: 'ph:squares-four-duotone' },
  { to: '/admin/thong-tin', label: 'Thông tin chung', icon: 'ph:storefront-duotone' },
  { to: '/admin/anh', label: 'Ảnh', icon: 'ph:images-duotone' },
  { to: '/admin/huan-luyen-vien', label: 'Huấn luyện viên', icon: 'ph:user-circle-duotone' },
  { to: '/admin/bang-gia', label: 'Dịch vụ & bảng giá', icon: 'ph:tag-duotone' },
  { to: '/admin/lich-tap', label: 'Lịch tập', icon: 'ph:calendar-dots-duotone' },
  { to: '/admin/danh-gia', label: 'Đánh giá', icon: 'ph:star-duotone' },
  { to: '/admin/tai-khoan', label: 'Tài khoản', icon: 'ph:shield-check-duotone' },
]

watch(() => route.path, () => { menuOpen.value = false })

async function logout() {
  await api.post('auth/logout')
  me.value = null
  await navigateTo('/admin/login')
}

useHead({ title: 'Quản trị · The Fit', meta: [{ name: 'robots', content: 'noindex, nofollow' }] })
</script>

<template>
  <div class="admin">
    <PToast position="top-right" />
    <PConfirmDialog />

    <header class="admin__top">
      <button type="button" class="admin__burger" aria-label="Mở menu" @click="menuOpen = !menuOpen">
        <Icon :name="menuOpen ? 'ph:x' : 'ph:list'" />
      </button>
      <span class="admin__brand">The Fit · Quản trị</span>
      <a href="/" target="_blank" class="admin__site"><Icon name="ph:arrow-square-out" /> Xem trang web</a>
    </header>

    <aside class="admin__side" :class="{ 'is-open': menuOpen }">
      <p class="admin__brand admin__brand--side">The Fit · Quản trị</p>
      <nav>
        <NuxtLink v-for="item in nav" :key="item.to" :to="item.to" class="admin__link" :class="{ 'is-active': route.path === item.to }">
          <Icon :name="item.icon" /> {{ item.label }}
        </NuxtLink>
      </nav>
      <div class="admin__account">
        <p v-if="me" class="admin__who"><Icon name="ph:user-duotone" /> {{ me.name || me.email }}</p>
        <a href="/" target="_blank" class="admin__link"><Icon name="ph:arrow-square-out" /> Xem trang web</a>
        <button type="button" class="admin__link" @click="logout"><Icon name="ph:sign-out" /> Đăng xuất</button>
      </div>
    </aside>

    <main class="admin__main">
      <slot />
    </main>

    <footer class="admin__status">
      <span><Icon name="ph:check-circle-duotone" /> {{ api.savedAt.value ? `Đã lưu lúc ${api.savedAt.value}` : 'Chưa có thay đổi trong phiên này' }}</span>
      <span class="muted">Thay đổi hiện lên trang web ngay sau khi lưu.</span>
    </footer>
  </div>
</template>

<style scoped>
.admin {
  --side: 15rem;
  min-height: 100vh; display: grid;
  grid-template-columns: var(--side) 1fr; grid-template-rows: 1fr auto;
  grid-template-areas: 'side main' 'side status';
  background: var(--bg); font-size: 0.95rem;
}
.admin__top { display: none; }
.admin__side {
  grid-area: side; position: sticky; top: 0; height: 100vh; overflow-y: auto;
  display: flex; flex-direction: column; gap: 0.25rem; padding: 1rem 0.75rem;
  background: var(--surface); border-right: 1px solid var(--line);
}
.admin__brand { font-weight: 600; letter-spacing: 0.04em; }
.admin__brand--side { padding: 0.25rem 0.6rem 1rem; border-bottom: 1px solid var(--line); margin-bottom: 0.5rem; }
.admin__side nav { display: grid; gap: 0.15rem; }
.admin__link {
  display: flex; align-items: center; gap: 0.6rem; width: 100%;
  padding: 0.55rem 0.6rem; border-radius: 6px; text-decoration: none; color: var(--text);
  font: inherit; background: none; border: 0; cursor: pointer; text-align: left;
}
.admin__link:hover { background: var(--bg-alt); }
.admin__link.is-active { background: var(--bg-alt); box-shadow: 3px 0 0 var(--accent) inset; font-weight: 600; }
.admin__account { margin-top: auto; padding-top: 0.75rem; border-top: 1px solid var(--line); display: grid; gap: 0.15rem; }
.admin__who { display: flex; align-items: center; gap: 0.5rem; padding: 0.4rem 0.6rem; color: var(--muted); font-size: 0.85rem; }
.admin__main { grid-area: main; padding: 1.5rem clamp(1rem, 3vw, 2.5rem) 3rem; min-width: 0; }
.admin__status {
  grid-area: status; position: sticky; bottom: 0; display: flex; flex-wrap: wrap; justify-content: space-between; gap: 0.5rem 1rem;
  padding: 0.45rem 1rem; font-size: 0.8rem; background: var(--bg-alt); border-top: 1px solid var(--line);
}
.admin__status span { display: inline-flex; align-items: center; gap: 0.35rem; }

@media (max-width: 899px) {
  .admin { grid-template-columns: 1fr; grid-template-rows: auto 1fr auto; grid-template-areas: 'top' 'main' 'status'; }
  .admin__top {
    grid-area: top; position: sticky; top: 0; z-index: 30; display: flex; align-items: center; gap: 0.75rem;
    padding: 0.6rem 1rem; background: var(--surface); border-bottom: 1px solid var(--line);
  }
  .admin__burger { font-size: 1.3rem; background: none; border: 0; color: var(--text); cursor: pointer; display: grid; }
  .admin__site { margin-left: auto; display: inline-flex; align-items: center; gap: 0.3rem; font-size: 0.85rem; }
  .admin__side { position: fixed; z-index: 40; top: 3.2rem; left: 0; height: calc(100vh - 3.2rem); width: min(17rem, 85vw); transform: translateX(-100%); transition: transform 0.2s ease; box-shadow: 10px 0 30px -15px rgb(0 0 0 / 0.5); }
  .admin__side.is-open { transform: none; }
  .admin__brand--side { display: none; }
}
</style>
