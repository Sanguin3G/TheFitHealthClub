import { useToast } from 'primevue/usetoast'

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'

/** Turns an API problem response into one readable Vietnamese line. */
function problemText(e: unknown): string {
  const data = (e as { data?: { errors?: Record<string, string[]>, detail?: string, title?: string } })?.data
  if (data?.errors) return Object.values(data.errors).flat().join(' ')
  if (data?.detail) return data.detail
  const status = (e as { statusCode?: number })?.statusCode
  if (status === 403) return 'Không có quyền thực hiện thao tác này.'
  if (status === 429) return 'Thao tác quá nhanh, thử lại sau một phút.'
  return 'Không kết nối được máy chủ. Thử lại sau.'
}

/**
 * Calls /api/admin/*. Adds the CSRF header, sends you to the login page if the session ended,
 * shows errors as a toast, and records the time of the last successful save for the status bar.
 */
export function useAdminApi() {
  const toast = useToast()
  const savedAt = useState<string | null>('admin-saved-at', () => null)
  const saveCount = useState('admin-save-count', () => 0)

  async function call<T>(method: Method, path: string, body?: unknown, quiet = false): Promise<T> {
    try {
      const result = await $fetch<T>(`/api/admin/${path}`, {
        method,
        body: body as Record<string, unknown> | FormData | undefined,
        headers: { 'X-Requested-With': 'thefit-admin' },
      })
      if (method !== 'GET') {
        savedAt.value = new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })
        saveCount.value++
      }
      return result
    }
    catch (e) {
      if ((e as { statusCode?: number }).statusCode === 401 && !path.startsWith('auth/login')) {
        await navigateTo('/admin/login')
      }
      else if (!quiet) {
        toast.add({ severity: 'error', summary: 'Chưa lưu được', detail: problemText(e), life: 6000 })
      }
      throw e
    }
  }

  return {
    get: <T>(path: string) => call<T>('GET', path),
    post: <T>(path: string, body?: unknown, quiet = false) => call<T>('POST', path, body, quiet),
    put: <T>(path: string, body: unknown) => call<T>('PUT', path, body),
    del: (path: string) => call<void>('DELETE', path),
    upload: (file: File) => {
      const form = new FormData()
      form.append('file', file)
      return call<{ url: string, width: number, height: number }>('POST', 'uploads', form)
    },
    problemText,
    savedAt,
    saveCount,
  }
}
