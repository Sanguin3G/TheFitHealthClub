// Visitor forms (contact, problem report, review) go to the API with the visitor's IP for rate limiting,
// and Resend's webhook for mail received at lienhe@ (inbound-email; the API checks its signature).
// Only these paths are forwarded; everything else under /api/public is read-only.
const FORMS = new Set(['contact', 'report', 'review', 'stat', 'inbound-email'])

export default defineEventHandler((event) => {
  const path = getRouterParam(event, 'path') ?? ''
  if (!FORMS.has(path)) throw createError({ statusCode: 404 })

  const { apiBase } = useRuntimeConfig(event)
  const clientIp = getRequestIP(event, { xForwardedFor: true }) ?? ''
  return proxyRequest(event, `${apiBase}/api/public/${path}`, {
    headers: { 'x-forwarded-for': clientIp },
  })
})
