// Sends a visitor form (contact, problem report, review) and turns any failure into something a visitor can act on.

export type FormFailure =
  | { kind: 'fields', fields: string[], messages: Record<string, string> } // fix these inputs
  | { kind: 'verify' } //                 the anti-bot check didn't pass
  | { kind: 'tooMany' } //                rate limited
  | { kind: 'tooBig' } //                 photos too large in total
  | { kind: 'offline' } //                no connection
  | { kind: 'server', code: string } //   our fault; code lets the developer find it in the logs

interface Problem { errors?: Record<string, string[]>, code?: string }

/**
 * Contact goes as JSON; review and report go as a multipart form so photos can ride along.
 * Empty values are left out, so the API sees "not given" rather than an empty string.
 */
export async function sendPublicForm(path: 'contact' | 'report' | 'review', body: Record<string, unknown>, photos: File[] = []): Promise<FormFailure | null> {
  let payload: Record<string, unknown> | FormData = body
  if (path !== 'contact') {
    const form = new FormData()
    for (const [k, v] of Object.entries(body)) if (v != null && v !== '') form.append(k, String(v))
    photos.forEach(p => form.append('photos', p, p.name))
    payload = form
  }
  try {
    await $fetch(`/api/public/${path}`, { method: 'POST', body: payload })
    return null
  }
  catch (e) {
    const err = e as { statusCode?: number, data?: Problem }
    const status = err.statusCode ?? 0
    if (status === 0) return { kind: 'offline' }
    if (status === 429) return { kind: 'tooMany' }
    if (status === 413) return { kind: 'tooBig' }
    if (status === 400 && err.data?.errors) {
      const fields = Object.keys(err.data.errors)
      if (fields.includes('token')) return { kind: 'verify' }
      const messages = Object.fromEntries(Object.entries(err.data.errors).map(([k, v]) => [k, v.join(' ')]))
      return { kind: 'fields', fields, messages }
    }
    return { kind: 'server', code: err.data?.code ?? String(status) }
  }
}
