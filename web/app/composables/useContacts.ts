import type { ContactChannel, ContactKind } from '~/types/site'

/** How each kind of contact looks and links. Shared by the public site and the admin. */
export const CONTACT_KINDS: Record<ContactKind, { icon: string, label: string, group: 'reach' | 'social' }> = {
  Phone: { icon: 'ph:phone-duotone', label: 'Điện thoại', group: 'reach' },
  Zalo: { icon: 'simple-icons:zalo', label: 'Zalo', group: 'reach' },
  Email: { icon: 'ph:envelope-simple-duotone', label: 'Email', group: 'reach' },
  WhatsApp: { icon: 'simple-icons:whatsapp', label: 'WhatsApp', group: 'reach' },
  WeChat: { icon: 'simple-icons:wechat', label: 'WeChat', group: 'reach' },
  Messenger: { icon: 'simple-icons:messenger', label: 'Messenger', group: 'social' },
  Facebook: { icon: 'simple-icons:facebook', label: 'Facebook', group: 'social' },
  TikTok: { icon: 'simple-icons:tiktok', label: 'TikTok', group: 'social' },
  Instagram: { icon: 'simple-icons:instagram', label: 'Instagram', group: 'social' },
  Website: { icon: 'ph:globe-duotone', label: 'Website', group: 'social' },
}

const digits = (v: string) => v.replace(/[^\d+]/g, '')

/** Link for a contact: tel:, Zalo/WhatsApp chat, mailto:, or the URL itself. WeChat IDs have no web link. */
export function contactHref(c: ContactChannel): string | null {
  switch (c.kind) {
    case 'Phone': return `tel:${digits(c.value)}`
    case 'Zalo': return `https://zalo.me/${digits(c.value).replace(/^\+84/, '0')}`
    case 'WhatsApp': return `https://wa.me/${digits(c.value).replace(/^0/, '84').replace(/^\+/, '')}`
    case 'Email': return `mailto:${c.value}`
    case 'WeChat': return null
    default: return /^https?:\/\//.test(c.value) ? c.value : `https://${c.value}`
  }
}

/** "0862088996" → "0862 088 996"; anything else is shown as typed. */
export function contactDisplay(c: ContactChannel): string {
  if (c.kind === 'Phone' || c.kind === 'Zalo' || c.kind === 'WhatsApp') {
    const d = c.value.replace(/\D/g, '')
    if (d.length === 10) return `${d.slice(0, 4)} ${d.slice(4, 7)} ${d.slice(7)}`
  }
  if (['Facebook', 'Messenger', 'TikTok', 'Instagram', 'Website'].includes(c.kind)) {
    return c.value.replace(/^https?:\/\/(www\.)?/, '').replace(/\/$/, '')
  }
  return c.value
}
