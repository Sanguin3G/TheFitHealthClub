// Forwards public reads to the .NET API, which is only reachable on the private network.
export default defineEventHandler((event) => {
  const { apiBase } = useRuntimeConfig(event)
  const path = getRouterParam(event, 'path') ?? ''
  const { search } = getRequestURL(event)
  const clientIp = getRequestIP(event, { xForwardedFor: true }) ?? ''

  return proxyRequest(event, `${apiBase}/api/public/${path}${search}`, {
    headers: { 'x-forwarded-for': clientIp },
  })
})
