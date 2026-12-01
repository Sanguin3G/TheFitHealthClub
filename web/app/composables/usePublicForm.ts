// Sends a visitor form (contact, problem report) and turns any failure into something a visitor can act on.

export type FormFailure =
  | { kind: 'fields', fields: string[] } // fix these inputs
  | { kind: 'verify' } //                 the anti-bot check didn't pass
  | { kind: 'tooMany' } //                rate limited
  | { kind: 'offline' } //                no connection
  | { kind: 'server', code: string } //   our fault; code lets the developer find it in the logs

interface Problem { status?: number, errors?: Record<string, string[]>, traceId?: string, code?: string }

export async function sendPublicForm(path: 'contact' | 'report' | 'review', body: Record<string, unknown>): Promise<FormFailure | null> {
  try {
    await $fetch(`/api/public/${path}`, { method: 'POST', body })
    return null
  }
  catch (e) {
    const err = e as { statusCode?: number, data?: Problem }
    const status = err.statusCode ?? 0
    if (status === 0) return { kind: 'offline' }
    if (status === 429) return { kind: 'tooMany' }
    if (status === 400 && err.data?.errors) {
      const fields = Object.keys(err.data.errors)
      return fields.includes('token') ? { kind: 'verify' } : { kind: 'fields', fields }
    }
    return { kind: 'server', code: err.data?.code ?? err.data?.traceId?.slice(-8) ?? String(status) }
  }
}
