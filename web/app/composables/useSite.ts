import type { LocalizedText, Site } from '~/types/site'

/** All site content, fetched once per request and shared across components. */
export function useSite() {
  return useFetch<Site>('/api/public/site', { key: 'site', dedupe: 'defer' })
}

/** Picks the current locale's text, falling back to Vietnamese. */
export function useLocalized() {
  const { locale } = useI18n()
  return (text?: LocalizedText | null) => {
    if (!text) return ''
    const value = text[locale.value as keyof LocalizedText]
    return value?.trim() ? value : text.vi
  }
}

/** Contact links derived from site settings. */
export function useContactLinks(site: Ref<Site | undefined>) {
  return computed(() => {
    const s = site.value
    if (!s) return null
    return {
      zalo: `https://zalo.me/${s.zaloPhone}`,
      call: `tel:${s.phone}`,
      messenger: s.socials.messengerUrl,
      facebook: s.socials.facebookUrl,
      tiktok: s.socials.tikTokUrl,
      directions: s.googleMapsUrl,
      appleMaps: `https://maps.apple.com/?ll=${s.latitude},${s.longitude}&q=${encodeURIComponent(s.brandName)}`,
    }
  })
}
