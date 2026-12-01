/** Site pages in menu order. Route names match files in app/pages; paths are localized per page. */
export const NAV_PAGES = [
  { name: 'space', icon: 'ph:barbell-duotone' },
  { name: 'pricing', icon: 'ph:tag-duotone' },
  { name: 'schedule', icon: 'ph:calendar-dots-duotone' },
  { name: 'coaches', icon: 'ph:user-circle-duotone' },
  { name: 'updates', icon: 'ph:share-network-duotone' },
  { name: 'reviews', icon: 'ph:star-duotone' },
  { name: 'contact', icon: 'ph:map-pin-duotone' },
] as const

export type NavPage = typeof NAV_PAGES[number]['name']

export function useNav() {
  const { t } = useI18n()
  const localePath = useLocalePath()
  return computed(() => NAV_PAGES.map(p => ({
    ...p,
    to: localePath({ name: p.name }),
    label: t(`nav.${p.name}`),
  })))
}
