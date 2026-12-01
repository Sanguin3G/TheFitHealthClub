// Photos uploaded by the owner live on the API; serve them from the site's own origin.
export default defineEventHandler((event) => {
  const { apiBase } = useRuntimeConfig(event)
  const path = getRouterParam(event, 'path') ?? ''
  return proxyRequest(event, `${apiBase}/media/${path}`)
})
