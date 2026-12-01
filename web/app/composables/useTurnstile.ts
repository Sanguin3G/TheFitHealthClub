// Cloudflare Turnstile: a free, mostly invisible check that the form is sent by a person.
// The script loads only when a form opens, so ordinary page views never contact Cloudflare.

interface TurnstileApi {
  render: (el: HTMLElement, opts: Record<string, unknown>) => string
  reset: (id: string) => void
  remove: (id: string) => void
}
declare global { interface Window { turnstile?: TurnstileApi } }

let loading: Promise<TurnstileApi> | null = null
function load(): Promise<TurnstileApi> {
  if (window.turnstile) return Promise.resolve(window.turnstile)
  loading ??= new Promise((resolve, reject) => {
    const s = document.createElement('script')
    s.src = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit'
    s.async = true
    s.onload = () => (window.turnstile ? resolve(window.turnstile) : reject(new Error('turnstile')))
    s.onerror = () => { loading = null; reject(new Error('turnstile')) }
    document.head.appendChild(s)
  })
  return loading
}

/** Renders the widget into `el`; `token` fills in once the visitor passes. */
export function useTurnstile(el: Ref<HTMLElement | undefined>) {
  const { public: { turnstileSiteKey } } = useRuntimeConfig()
  const { locale } = useI18n()
  const token = ref('')
  const failed = ref(false)
  let id: string | null = null
  let api: TurnstileApi | null = null

  async function mount() {
    if (!el.value || id) return
    try {
      api = await load()
      id = api.render(el.value, {
        sitekey: turnstileSiteKey,
        language: locale.value === 'zh' ? 'zh-cn' : locale.value,
        appearance: 'interaction-only',
        callback: (t: string) => { token.value = t; failed.value = false },
        'expired-callback': () => { token.value = '' },
        'error-callback': () => { failed.value = true },
      })
    }
    catch { failed.value = true }
  }
  function reset() { token.value = ''; if (api && id) api.reset(id) }
  function unmount() { if (api && id) api.remove(id); id = null; token.value = '' }

  return { token, failed, mount, reset, unmount }
}
