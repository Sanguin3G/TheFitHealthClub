import type { AdminMe } from '~/types/admin'

const systemOnlyPaths = ['/admin/thong-bao', '/admin/email', '/admin/bao-mat']

// Admin pages need a signed-in account; Staff accounts cannot open system/security screens.
export default defineNuxtRouteMiddleware(async (to) => {
  if (to.path === '/admin/login') return
  const me = useState<AdminMe | null>('admin-me', () => null)
  if (!me.value) {
    try {
      me.value = await $fetch<AdminMe>('/api/admin/auth/me')
    }
    catch {
      return navigateTo({ path: '/admin/login', query: { next: to.fullPath } })
    }
  }
  const isSystemAdmin = me.value.roles.includes('Owner') || me.value.roles.includes('Developer')
  if (!isSystemAdmin && systemOnlyPaths.some(p => to.path.startsWith(p))) {
    return navigateTo('/admin')
  }
})
