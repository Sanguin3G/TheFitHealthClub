// Visitor forms (contact, problem report) go to the API with the visitor's IP for rate limiting.
// Only these two paths are forwarded; everything else under /api/public is read-only.
const FORMS = new Set(['contact', 'report'])

export default defineEventHandler((event) => {
  const path = getRouterParam(event, 'path') ?? ''
  if (!FORMS.has(path)) throw createError({ statusCode: 404 })

  const { apiBase } = useRuntimeConfig(event)
  const clientIp = getRequestIP(event, { xForwardedFor: true }) ?? ''
  return proxyRequest(event, `${apiBase}/api/public/${path}`, {
    headers: { 'x-forwarded-for': clientIp },
  })
})
