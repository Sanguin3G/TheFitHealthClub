// Facebook's own embed script. A Facebook post is as tall as its text and photos, and only this script
// learns that height and sizes the frame to it; a plain iframe has to guess, so it either cuts off the
// like/comment bar or leaves blank space. It loads only when a visitor opens a Facebook post.

interface FacebookApi {
  init: (opts: Record<string, unknown>) => void
  XFBML: { parse: (el?: HTMLElement, done?: () => void) => void }
}
declare global { interface Window { FB?: FacebookApi, fbAsyncInit?: () => void } }

const SDK_LOCALES: Record<string, string> = { vi: 'vi_VN', en: 'en_US', zh: 'zh_CN' }
let loading: Promise<FacebookApi> | null = null

function load(locale: string): Promise<FacebookApi> {
  if (window.FB) return Promise.resolve(window.FB)
  loading ??= new Promise((resolve, reject) => {
    window.fbAsyncInit = () => {
      window.FB!.init({ xfbml: false, version: 'v21.0' })
      resolve(window.FB!)
    }
    if (!document.getElementById('fb-root')) {
      const root = document.createElement('div')
      root.id = 'fb-root'
      document.body.prepend(root)
    }
    const s = document.createElement('script')
    s.src = `https://connect.facebook.net/${SDK_LOCALES[locale] ?? 'vi_VN'}/sdk.js`
    s.async = true
    s.crossOrigin = 'anonymous'
    s.onerror = () => { loading = null; reject(new Error('facebook-sdk')) }
    document.head.appendChild(s)
  })
  return loading
}

/** Turns the `.fb-post` placeholders inside `el` into Facebook posts sized to their content. */
export async function renderFacebookEmbeds(el: HTMLElement, locale: string): Promise<void> {
  const fb = await load(locale)
  await new Promise<void>(done => fb.XFBML.parse(el, done))
}
