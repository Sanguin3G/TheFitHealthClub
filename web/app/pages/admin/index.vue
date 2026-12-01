<script setup lang="ts">
import type { ChangeEntry } from '~/types/admin'
import type { ScheduleWeek, Site } from '~/types/site'

// Home screen for the owner: what's happening today, what needs doing (in plain words, each with a button),
// how complete the site is, shortcuts, and what changed recently.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const { summary, refresh } = useAdminCounts()
const me = useState<{ email: string, name: string } | null>('admin-me')
const today = vnToday()
const site = ref<Site>()
const schedule = ref<ScheduleWeek>()
const changes = ref<ChangeEntry[]>([])

onMounted(async () => {
  refresh()
  ;[site.value, schedule.value, changes.value] = await Promise.all([
    $fetch<Site>('/api/public/site'),
    $fetch<ScheduleWeek>(`/api/public/schedule?from=${today}&days=1`),
    api.get<ChangeEntry[]>('changes'),
  ])
})

const hour = new Date().getHours()
const greeting = hour < 11 ? 'Chào buổi sáng' : hour < 14 ? 'Chào buổi trưa' : hour < 18 ? 'Chào buổi chiều' : 'Chào buổi tối'
const dateLabel = new Date().toLocaleDateString('vi-VN', { weekday: 'long', day: 'numeric', month: 'numeric', timeZone: 'Asia/Ho_Chi_Minh' })

// Today's hours: a special day (holiday) wins over the weekly hours.
const hours = computed(() => {
  const s = site.value
  if (!s) return null
  const special = s.specialHours.find(x => x.date === today)
  if (special) return special.isClosed ? 'Nghỉ (ngày đặc biệt)' : `${special.opens?.slice(0, 5)}–${special.closes?.slice(0, 5)} (giờ đặc biệt)`
  const weekly = s.openingHours.find(h => h.day === dayOf(today))
  return weekly?.opens ? `${weekly.opens.slice(0, 5)}–${weekly.closes?.slice(0, 5)}` : 'Nghỉ'
})
const typeName = (id: number) => site.value?.classTypes.find(t => t.id === id)?.name.vi ?? 'Lớp'
const coachName = (id: number | null) => site.value?.coaches.find(c => c.id === id)?.name ?? ''

// Plain-language to-do list, most urgent first.
interface Task { icon: string, text: string, to: string, action: string, urgent?: boolean }
const confirmAreas: { key: string, label: string, to: string }[] = [
  { key: 'settings', label: 'thông tin chung (địa chỉ, giờ mở cửa, liên hệ)', to: '/admin/thong-tin' },
  { key: 'plans', label: 'gói tập và giá', to: '/admin/bang-gia' },
  { key: 'services', label: 'dịch vụ', to: '/admin/bang-gia' },
  { key: 'coaches', label: 'hồ sơ huấn luyện viên', to: '/admin/huan-luyen-vien' },
  { key: 'classSlots', label: 'lớp trong lịch tập', to: '/admin/lich-tap' },
  { key: 'classTypes', label: 'loại lớp', to: '/admin/lich-tap' },
  { key: 'media', label: 'ảnh', to: '/admin/anh' },
  { key: 'socialPosts', label: 'bài đăng mạng xã hội', to: '/admin/tin-tuc' },
  { key: 'goals', label: 'mục tiêu ở trang Bảng giá', to: '/admin/bang-gia' },
  { key: 'faqs', label: 'câu hỏi thường gặp', to: '/admin/bang-gia' },
]
const tasks = computed<Task[]>(() => {
  const s = summary.value
  if (!s) return []
  const list: Task[] = []
  if (s.newRequests) list.push({ icon: 'ph:phone-call-duotone', text: `${s.newRequests} khách đang chờ bạn gọi lại hoặc nhắn Zalo`, to: '/admin/hop-thu', action: 'Xem khách', urgent: true })
  if (s.urgentAlerts) list.push({ icon: 'ph:warning-octagon-duotone', text: `${s.urgentAlerts} thông báo quan trọng (đăng nhập lạ hoặc lỗi máy chủ)`, to: '/admin/thong-bao', action: 'Xem ngay', urgent: true })
  if (s.pendingReviews) list.push({ icon: 'ph:star-duotone', text: `${s.pendingReviews} đánh giá mới đang chờ bạn duyệt`, to: '/admin/danh-gia', action: 'Duyệt' })
  if (s.newReports) list.push({ icon: 'ph:bug-beetle-duotone', text: `${s.newReports} báo lỗi trang web từ khách`, to: '/admin/hop-thu?tab=bao-loi', action: 'Xem' })
  for (const a of confirmAreas) {
    const n = s.toConfirm[a.key] ?? 0
    if (n) list.push({ icon: 'ph:seal-question-duotone', text: a.key === 'settings' ? `Kiểm tra lại ${a.label}` : `Kiểm tra lại ${n} ${a.label}`, to: a.to, action: 'Kiểm tra' })
  }
  return list
})

// "Trang web đã hoàn thiện": share of items no longer marked "needs confirmation".
const progress = computed(() => {
  const s = summary.value
  if (!s) return 0
  const keys = Object.keys(s.totals)
  const total = keys.reduce((n, k) => n + (s.totals[k] ?? 0), 0)
  const flagged = keys.reduce((n, k) => n + Math.min(s.toConfirm[k] ?? 0, s.totals[k] ?? 0), 0)
  return total ? Math.round((1 - flagged / total) * 100) : 100
})

const quick = [
  { to: '/admin/anh', icon: 'ph:camera-plus-duotone', label: 'Thêm ảnh' },
  { to: '/admin/bang-gia', icon: 'ph:currency-circle-dollar-duotone', label: 'Đổi giá' },
  { to: '/admin/lich-tap', icon: 'ph:calendar-plus-duotone', label: 'Sửa lịch tập' },
  { to: '/admin/tin-tuc', icon: 'ph:share-network-duotone', label: 'Đăng bài mạng XH' },
  { to: '/admin/bao-cao', icon: 'ph:file-xls-duotone', label: 'Báo cáo & Excel' },
  { to: '/admin/thong-tin', icon: 'ph:megaphone-simple-duotone', label: 'Đăng thông báo' },
]

const areaLabels: Record<string, string> = {
  'settings': 'Thông tin chung', 'coaches': 'Huấn luyện viên', 'services': 'Dịch vụ', 'plans': 'Bảng giá', 'goals': 'Mục tiêu',
  'faqs': 'Câu hỏi', 'class-types': 'Loại lớp', 'class-slots': 'Lịch tập', 'class-exceptions': 'Lịch tập', 'special-hours': 'Ngày đặc biệt',
  'reviews': 'Đánh giá', 'media': 'Ảnh', 'social-posts': 'Bài đăng & mạng XH', 'reports': 'Báo cáo email',
}
const actionLabels: Record<string, string> = { added: 'Thêm', updated: 'Sửa', deleted: 'Xoá', reordered: 'Đổi thứ tự' }
const ago = (iso: string) => {
  const m = (Date.now() - new Date(iso).getTime()) / 60_000
  return m < 1 ? 'vừa xong' : m < 60 ? `${Math.floor(m)} phút trước` : m < 1440 ? `${Math.floor(m / 60)} giờ trước` : `${Math.floor(m / 1440)} ngày trước`
}

const inspector = useInspector()
watchEffect(() => {
  inspector.value = {
    previewPath: '/',
    previewLabel: 'trang chủ',
    stats: summary.value ? [{ label: 'Nội dung đã kiểm tra', value: progress.value, total: 100 }] : [],
    selected: null,
    tips: ['Mỗi thay đổi hiện lên trang web ngay sau khi lưu.', 'Chưa chắc chỗ nào? Bấm "Báo lỗi" ở thanh dưới cùng để hỏi người phát triển.'],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head">
      <div>
        <h1>{{ greeting }}{{ me?.name ? `, ${me.name}` : '' }}</h1>
        <p class="muted cap">{{ dateLabel }}</p>
      </div>
    </header>

    <div class="grid">
      <!-- Today -->
      <section class="panel">
        <h2><Icon name="ph:sun-horizon-duotone" /> Hôm nay</h2>
        <p class="today__hours"><Icon name="ph:clock-duotone" /> Giờ mở cửa: <strong>{{ hours ?? '…' }}</strong></p>
        <ul v-if="schedule?.classes.length" class="today__classes">
          <li v-for="c in schedule.classes" :key="`${c.slotId}-${c.start}`" :class="{ 'is-off': c.status === 'Cancelled' }">
            <strong>{{ c.start.slice(0, 5) }}</strong> {{ typeName(c.classTypeId) }}
            <span class="muted">{{ coachName(c.coachId) }}</span>
            <span v-if="c.status === 'Cancelled'" class="chip chip--off">Huỷ</span>
            <span v-else-if="c.status === 'Changed'" class="chip chip--warn">Đổi lịch</span>
          </li>
        </ul>
        <p v-else-if="schedule" class="muted">Hôm nay không có lớp nhóm.</p>
        <NuxtLink to="/admin/lich-tap" class="more">Mở lịch tập →</NuxtLink>
      </section>

      <!-- To do -->
      <section class="panel">
        <h2><Icon name="ph:list-checks-duotone" /> Việc cần làm</h2>
        <p v-if="summary && !tasks.length" class="done"><Icon name="ph:confetti-duotone" /> Không còn việc gì. Trang web đã sẵn sàng!</p>
        <ul class="tasks">
          <li v-for="t in tasks" :key="t.text" :class="{ 'is-urgent': t.urgent }">
            <Icon :name="t.icon" class="tasks__icon" />
            <span>{{ t.text }}</span>
            <NuxtLink :to="t.to" class="tasks__go">{{ t.action }} →</NuxtLink>
          </li>
        </ul>
      </section>
    </div>

    <!-- Progress -->
    <section class="panel">
      <div class="progress__head">
        <h2><Icon name="ph:flag-checkered-duotone" /> Trang web đã hoàn thiện {{ progress }}%</h2>
        <span class="muted">Mục có nhãn "Cần kiểm tra" được lấy từ Facebook / Google Maps hoặc viết tạm. Chúng vẫn hiện trên trang; bấm "Đúng rồi" khi đã kiểm tra, hoặc sửa rồi lưu.</span>
      </div>
      <div class="bar" role="progressbar" :aria-valuenow="progress" aria-valuemin="0" aria-valuemax="100"><i :style="{ width: `${progress}%` }" /></div>
    </section>

    <div class="grid">
      <!-- Shortcuts -->
      <section class="panel">
        <h2><Icon name="ph:lightning-duotone" /> Làm nhanh</h2>
        <div class="quick">
          <NuxtLink v-for="q in quick" :key="q.to + q.label" :to="q.to" class="quick__item"><Icon :name="q.icon" /> {{ q.label }}</NuxtLink>
          <a href="/" target="_blank" class="quick__item"><Icon name="ph:globe-duotone" /> Xem trang web</a>
        </div>
      </section>

      <!-- Recent changes -->
      <section class="panel">
        <h2><Icon name="ph:clock-counter-clockwise-duotone" /> Thay đổi gần đây</h2>
        <p v-if="!changes.length" class="muted">Chưa có thay đổi nào.</p>
        <ul class="changes">
          <li v-for="c in changes" :key="c.id">
            <span class="chip">{{ actionLabels[c.action] ?? c.action }}</span>
            <span>{{ areaLabels[c.area] ?? c.area }}<template v-if="c.title">: {{ c.title }}</template></span>
            <span class="muted changes__when">{{ ago(c.at) }}</span>
          </li>
        </ul>
      </section>
    </div>
  </div>
</template>

<style scoped>
.cap::first-letter { text-transform: uppercase; }
.grid { display: grid; gap: 1.25rem; }
@media (min-width: 1000px) { .grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
.grid > .panel { margin: 0; }
.today__hours { display: flex; align-items: center; gap: 0.4rem; }
.today__classes { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.35rem; }
.today__classes li { display: flex; gap: 0.6rem; align-items: center; padding: 0.35rem 0; border-bottom: 1px dashed var(--line); }
.today__classes li.is-off { opacity: 0.6; text-decoration: line-through; }
.more { font-size: 0.9rem; justify-self: start; }
.done { display: flex; align-items: center; gap: 0.5rem; color: #2d7a55; }
.tasks { list-style: none; margin: 0; padding: 0; display: grid; }
.tasks li { display: flex; align-items: center; gap: 0.65rem; padding: 0.6rem 0.25rem; border-bottom: 1px solid var(--line); }
.tasks li:last-child { border-bottom: 0; }
.tasks li.is-urgent { box-shadow: 3px 0 0 #c0392b inset; padding-left: 0.75rem; font-weight: 500; }
.tasks__icon { font-size: 1.25rem; color: var(--accent); }
.tasks li.is-urgent .tasks__icon { color: #c0392b; }
.tasks__go { margin-left: auto; white-space: nowrap; font-size: 0.9rem; font-weight: 500; }
.progress__head { display: grid; gap: 0.2rem; }
.progress__head .muted { font-size: 0.88rem; }
.bar { height: 0.7rem; border-radius: 999px; background: var(--bg-alt); border: 1px solid var(--line); overflow: hidden; }
.bar i { display: block; height: 100%; background: linear-gradient(90deg, var(--brand-hi), var(--accent)); transition: width 0.6s ease; }
.quick { display: grid; grid-template-columns: repeat(auto-fill, minmax(9rem, 1fr)); gap: 0.5rem; }
.quick__item {
  display: flex; align-items: center; gap: 0.5rem; padding: 0.7rem 0.8rem; text-decoration: none; font-size: 0.92rem;
  border: 1px solid var(--line); border-radius: 6px; background: var(--bg); color: var(--text);
}
.quick__item:hover { border-color: var(--accent); }
.quick__item .iconify { font-size: 1.3rem; color: var(--accent); }
.changes { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.1rem; font-size: 0.9rem; }
.changes li { display: flex; align-items: center; gap: 0.5rem; padding: 0.35rem 0; border-bottom: 1px dashed var(--line); }
.changes__when { margin-left: auto; white-space: nowrap; font-size: 0.8rem; }
</style>
