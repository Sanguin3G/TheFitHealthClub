// Admin calls go to the .NET API on the private network. Cookies and the CSRF header pass through,
// and the API's session cookie comes back on the site's own domain.
export default defineEventHandler((event) => {
  const { apiBase } = useRuntimeConfig(event)
  const path = getRouterParam(event, 'path') ?? ''
  const { search } = getRequestURL(event)
  const clientIp = getRequestIP(event, { xForwardedFor: true }) ?? ''

  return proxyRequest(event, `${apiBase}/api/admin/${path}${search}`, {
    headers: { 'x-forwarded-for': clientIp },
  })
})
