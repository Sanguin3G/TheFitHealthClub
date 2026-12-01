/** Masks visitor contact details on screen until the owner presses "Hiện" (shoulder-surfing, screenshots, screen sharing). */
export function maskPhone(phone: string | null | undefined) {
  if (!phone) return ''
  const d = phone.replace(/\D/g, '')
  return d.length < 6 ? '•••' : `${d.slice(0, 2)}•• ••• ${d.slice(-3)}`
}

export function maskEmail(email: string | null | undefined) {
  if (!email) return ''
  const at = email.indexOf('@')
  return at <= 0 ? '•••' : `${email[0]}•••${email.slice(at)}`
}

export function maskContact(value: string | null | undefined) {
  return value?.includes('@') ? maskEmail(value) : maskPhone(value)
}
