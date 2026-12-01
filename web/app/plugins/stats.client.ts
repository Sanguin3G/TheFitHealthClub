// Anonymous counts for the owner's weekly/monthly report: which pages are viewed, and how often
// visitors tap Zalo / call / Messenger / directions / the enquiry form. No cookies, no ids, nothing personal:
// the API only keeps daily totals per page and per channel (see StatEndpoint.cs).

const CHANNELS: [RegExp, string][] = [
  [/^https?:\/\/(?:www\.)?zalo\.me\//, 'zalo'],
  [/^tel:/, 'call'],
  [/^https?:\/\/(?:www\.)?(?:m\.me|messenger\.com)\//, 'messenger'],
  [/^https?:\/\/(?:www\.)?(?:google\.[a-z.]+\/maps|maps\.google\.|maps\.app\.goo\.gl|maps\.apple\.com)/, 'directions'],
  [/^https?:\/\/(?:www\.|m\.)?facebook\.com\//, 'facebook'],
  [/^https?:\/\/(?:www\.)?tiktok\.com\//, 'tiktok'],
  [/^https?:\/\/(?:www\.)?instagram\.com\//, 'instagram'],
]

function send(kind: 'view' | 'click', key: string) {
  const body = JSON.stringify({ kind, key })
  try {
    if (!navigator.sendBeacon?.('/api/public/stat', new Blob([body], { type: 'application/json' })))
      fetch('/api/public/stat', { method: 'POST', body, headers: { 'Content-Type': 'application/json' }, keepalive: true }).catch(() => {})
  }
  catch { /* counting must never break the page */ }
}

export default defineNuxtPlugin((nuxtApp) => {
  const router = useRouter()
  const getBaseName = useRouteBaseName()

  // One view per page visit (the first load and the router can both report the same page); the admin is never counted.
  let lastPath = ''
  const view = () => {
    const route = router.currentRoute.value
    if (route.path.startsWith('/admin') || route.path === lastPath) return
    lastPath = route.path
    const name = getBaseName(route)
    if (name) send('view', String(name))
  }
  nuxtApp.hook('app:mounted', view)
  router.afterEach(() => view())

  // Contact taps, wherever the link is (dock, footer, contact page, pricing).
  document.addEventListener('click', (e) => {
    if (router.currentRoute.value.path.startsWith('/admin')) return
    const a = (e.target as Element | null)?.closest?.('a[href]') as HTMLAnchorElement | null
    if (!a) return
    const hit = CHANNELS.find(([re]) => re.test(a.href))
    if (hit) send('click', hit[1])
  }, { capture: true, passive: true })

  // Opening the enquiry / free-trial form.
  const ask = useAsk()
  watch(() => ask.state.value.open, (open) => { if (open) send('click', 'ask') })
})
