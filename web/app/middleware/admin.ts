// Admin pages need a signed-in owner; everyone else goes to the login page.
export default defineNuxtRouteMiddleware(async (to) => {
  if (to.path === '/admin/login') return
  const me = useState<{ email: string, name: string, twoFactorEnabled: boolean } | null>('admin-me', () => null)
  if (me.value) return
  try {
    me.value = await $fetch('/api/admin/auth/me')
  }
  catch {
    return navigateTo({ path: '/admin/login', query: { next: to.fullPath } })
  }
})
