import { useToast } from 'primevue/usetoast'

type Method = 'GET' | 'POST' | 'PUT' | 'DELETE'

/** A failed request, explained for the owner: what happened, what to do, and a code for the developer. */
export interface Explained { title: string, detail: string, code?: string }

// API field keys → the label the owner sees on the form.
const FIELDS: Record<string, string> = {
  name: 'Tên', brandName: 'Tên phòng tập', phone: 'Số điện thoại', contacts: 'Liên hệ', file: 'Ảnh', url: 'Link',
  color: 'Màu', durationMinutes: 'Thời lượng', text: 'Nội dung', authorName: 'Tên khách', question: 'Câu hỏi',
  answer: 'Trả lời', intensity: 'Cường độ', code: 'Mã xác minh', description: 'Mô tả', title: 'Tiêu đề',
  recipients: 'Email nhận báo cáo', monthlyDay: 'Ngày gửi hằng tháng', sendHour: 'Giờ gửi', smtp: 'Máy chủ email',
  senderName: 'Tên người gửi', notifyEmails: 'Email nhận khách mới', alertEmails: 'Email nhận báo lỗi', test: 'Email thử',
  forwardEmails: 'Email nhận chuyển tiếp', blockedSenders: 'Danh sách chặn', inboundDailyLimit: 'Giới hạn mỗi ngày', forward: 'Chuyển tiếp',
}

/** Turns any API failure into plain Vietnamese. Never shows a bare status number. */
export function explain(e: unknown): Explained {
  const err = e as { statusCode?: number, data?: { errors?: Record<string, string[]>, detail?: string, code?: string } }
  const status = err?.statusCode ?? 0
  const data = err?.data
  const code = data?.code
  if (status === 0) return { title: 'Không kết nối được máy chủ', detail: 'Kiểm tra mạng Wi-Fi hoặc 4G. Thay đổi chưa được lưu: giữ nguyên trang này và bấm Lưu lại khi có mạng.' }
  if (status === 400 && data?.errors) {
    const lines = Object.entries(data.errors).map(([k, v]) => (FIELDS[k] ? `${FIELDS[k]}: ${v.join(' ')}` : v.join(' ')))
    return { title: 'Chưa lưu được: có ô cần sửa', detail: lines.join(' '), code }
  }
  // A 401 with an explanation comes from the sign-in itself (wrong password or code), not an ended session.
  if (status === 401 && data?.detail) return { title: 'Chưa đăng nhập được', detail: data.detail }
  if (status === 401) return { title: 'Phiên đăng nhập đã hết', detail: 'Vì an toàn, trang tự đăng xuất sau một thời gian. Hãy đăng nhập lại; phần bạn đang sửa chưa được lưu.' }
  if (status === 403) return { title: 'Trang quản trị cần tải lại', detail: 'Bấm F5 (hoặc kéo trang xuống trên điện thoại) để tải lại, rồi thử lại.', code }
  if (status === 404) return { title: 'Mục này không còn nữa', detail: 'Có thể nó đã bị xóa ở máy khác. Tải lại trang để xem danh sách mới nhất.', code }
  if (status === 413) return { title: 'File quá lớn', detail: 'Mỗi ảnh tối đa 15 MB. Chọn ảnh nhỏ hơn rồi thử lại.' }
  if (status === 423) return { title: 'Tài khoản đang tạm khóa', detail: data?.detail ?? 'Đợi 15 phút rồi thử lại.' }
  if (status === 429) return { title: 'Thao tác quá nhanh', detail: 'Hệ thống tạm chặn để chống dò mật khẩu và spam. Đợi khoảng 1 phút rồi thử lại.' }
  if (status === 502 || status === 503 || status === 504) return { title: 'Máy chủ dữ liệu đang khởi động lại', detail: 'Thường mất dưới 1 phút. Thay đổi chưa được lưu: đợi một chút rồi bấm Lưu lại.', code }
  if (data?.detail && status < 500) return { title: 'Chưa thực hiện được', detail: data.detail, code }
  return {
    title: 'Máy chủ gặp lỗi, thay đổi chưa được lưu',
    detail: `Thử lại một lần nữa. Nếu vẫn lỗi, bấm "Báo lỗi" ở thanh dưới cùng${code ? ` và ghi mã ${code}` : ''}.`,
    code,
  }
}

/** One line, for small spaces (upload list, login box). */
function problemText(e: unknown): string {
  const x = explain(e)
  return `${x.title}. ${x.detail}${x.code ? ` (mã ${x.code})` : ''}`
}

/**
 * Calls /api/admin/*. Adds the CSRF header, sends you to the login page if the session ended,
 * shows errors as a plain-language toast, and records the time of the last successful save for the status bar.
 */
export function useAdminApi() {
  const toast = useToast()
  const savedAt = useState<string | null>('admin-saved-at', () => null)
  const saveCount = useState('admin-save-count', () => 0)
  const lastError = useState<Explained | null>('admin-last-error', () => null)

  async function call<T>(method: Method, path: string, body?: unknown, quiet = false): Promise<T> {
    try {
      const result = await $fetch<T>(`/api/admin/${path}`, {
        method,
        body: body as Record<string, unknown> | FormData | undefined,
        headers: { 'X-Requested-With': 'thefit-admin' },
      })
      // Signing in and test emails save nothing, so they don't count as "Đã lưu lúc".
      if (method !== 'GET' && !/^(auth\/(login|logout|forgot|reset)|email\/test|reports\/send)/.test(path)) {
        savedAt.value = new Date().toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' })
        saveCount.value++
      }
      return result
    }
    catch (e) {
      const status = (e as { statusCode?: number }).statusCode
      if (status === 401 && !/^auth\/(login|forgot|reset)/.test(path)) {
        await navigateTo('/admin/login')
      }
      else if (!quiet) {
        const x = explain(e)
        lastError.value = x
        console.error(`[admin] ${method} ${path} failed`, x.code ?? '', e) // full details for the developer
        toast.add({ severity: 'error', summary: x.title, detail: x.code ? `${x.detail} Mã lỗi: ${x.code}.` : x.detail, life: 10000 })
      }
      throw e
    }
  }

  return {
    get: <T>(path: string) => call<T>('GET', path),
    post: <T>(path: string, body?: unknown, quiet = false) => call<T>('POST', path, body, quiet),
    put: <T>(path: string, body: unknown) => call<T>('PUT', path, body),
    del: (path: string) => call<void>('DELETE', path),
    /** Multipart form with optional photos (problem report). Empty values are left out. */
    postForm: (path: string, fields: Record<string, unknown>, files: File[] = []) => {
      const form = new FormData()
      for (const [k, v] of Object.entries(fields)) if (v != null && v !== '') form.append(k, String(v))
      files.forEach(f => form.append('photos', f, f.name))
      return call<void>('POST', path, form)
    },
    upload: (file: File) => {
      const form = new FormData()
      form.append('file', file)
      return call<{ url: string, width: number, height: number }>('POST', 'uploads', form, true)
    },
    problemText,
    savedAt,
    saveCount,
    lastError,
  }
}
