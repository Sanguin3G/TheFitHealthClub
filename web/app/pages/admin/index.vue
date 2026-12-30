<script setup lang="ts">
import type { AdminMe, AdminReportPreview, ChangeEntry } from '~/types/admin'
import type { Occurrence, ScheduleWeek, Site } from '~/types/site'

// Owner's home screen, read top to bottom:
// 1. Today (hours, classes, or the next classes) beside what needs doing now.
// 2. One row of shortcuts.
// 3. How the website did this week, beside what changed recently.
definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const { summary, refresh } = useAdminCounts()
const me = useState<AdminMe | null>('admin-me')
const canSeeAlerts = computed(() => !me.value?.roles || me.value.roles.includes('Owner') || me.value.roles.includes('Developer'))
const today = vnToday()
const site = ref<Site>()
const season = useSeason(() => site.value?.seasons)
const week = ref<ScheduleWeek>()
const changes = ref<ChangeEntry[]>([])
const stats = ref<AdminReportPreview>()
const statsFailed = ref(false)
const loaded = ref(false)

onMounted(async () => {
  refresh()
  ;[site.value, week.value, changes.value, stats.value] = await Promise.all([
    $fetch<Site>('/api/public/site'),
    $fetch<ScheduleWeek>(`/api/public/schedule?from=${today}&days=7`),
    api.get<ChangeEntry[]>('changes').catch(() => []),
    api.get<AdminReportPreview>('reports/preview?period=weekly').catch(() => { statsFailed.value = true; return undefined }),
  ])
  loaded.value = true
})

const hour = new Date().getHours()
const greeting = hour < 11 ? 'Chào buổi sáng' : hour < 14 ? 'Chào buổi trưa' : hour < 18 ? 'Chào buổi chiều' : 'Chào buổi tối'
const dateLabel = new Date().toLocaleDateString('vi-VN', { weekday: 'long', day: 'numeric', month: 'numeric', timeZone: 'Asia/Ho_Chi_Minh' })

// ── Today ──
const hours = computed(() => {
  const s = site.value
  if (!s) return null
  const special = s.specialHours.find(x => x.date === today)
  if (special) return special.isClosed ? 'Nghỉ (ngày đặc biệt)' : `${special.opens?.slice(0, 5)}–${special.closes?.slice(0, 5)} (giờ đặc biệt)`
  const weekly = s.openingHours.find(h => h.day === dayOf(today))
  return weekly?.opens ? `${weekly.opens.slice(0, 5)}–${weekly.closes?.slice(0, 5)}` : 'Nghỉ'
})
const typeOf = (id: number) => site.value?.classTypes.find(t => t.id === id)
const coachName = (id: number | null) => site.value?.coaches.find(c => c.id === id)?.name ?? ''
const todayClasses = computed(() => (week.value?.classes ?? []).filter(c => c.date === today))
// No group class today: show the next few this week instead of an empty box.
const nextClasses = computed(() => (week.value?.classes ?? []).filter(c => c.date > today && c.status !== 'Cancelled').slice(0, 3))
// Short day label that fits a phone row: "T4 02/12", "CN 06/12".
const dayShort = (iso: string) => {
  const d = new Date(`${iso}T00:00:00`)
  const wd = d.getDay() === 0 ? 'CN' : `T${d.getDay() + 1}`
  return `${wd} ${String(d.getDate()).padStart(2, '0')}/${String(d.getMonth() + 1).padStart(2, '0')}`
}
const classLabel = (c: Occurrence) => typeOf(c.classTypeId)?.name.vi ?? 'Lớp'

// ── To do: urgent things first, then the content checklist folded into one group ──
interface Task { icon: string, text: string, to: string, action: string, urgent?: boolean }
const tasks = computed<Task[]>(() => {
  const s = summary.value
  if (!s) return []
  const list: Task[] = []
  if (s.newRequests) list.push({ icon: 'ph:phone-call-duotone', text: `${s.newRequests} khách đang chờ bạn gọi lại hoặc nhắn Zalo`, to: '/admin/hop-thu', action: 'Xem khách', urgent: true })
  if (s.urgentAlerts) list.push({ icon: 'ph:warning-octagon-duotone', text: `${s.urgentAlerts} thông báo quan trọng (đăng nhập lạ hoặc lỗi máy chủ)`, to: '/admin/thong-bao', action: 'Xem ngay', urgent: true })
  if (s.pendingReviews) list.push({ icon: 'ph:star-duotone', text: `${s.pendingReviews} đánh giá mới đang chờ bạn duyệt`, to: '/admin/danh-gia', action: 'Duyệt' })
  if (s.newInbound) list.push({ icon: 'ph:envelope-simple-duotone', text: `${s.newInbound} email gửi tới lienhe@ đang chờ bạn xem (chưa chuyển tiếp)`, to: '/admin/hop-thu?tab=email', action: 'Xem' })
  if (s.newReports) list.push({ icon: 'ph:bug-beetle-duotone', text: `${s.newReports} báo lỗi trang web từ khách`, to: '/admin/hop-thu?tab=bao-loi', action: 'Xem' })
  if (canSeeAlerts.value && stats.value && !stats.value.mailConfigured)
    list.push({ icon: 'ph:envelope-simple-open-duotone', text: 'Email chưa được cài: chưa gửi được thông báo khách mới và báo cáo tuần', to: '/admin/email', action: 'Xem' })
  return list
})

const checklist: { key: string, label: string, to: string }[] = [
  { key: 'settings', label: 'Thông tin chung', to: '/admin/thong-tin' },
  { key: 'plans', label: 'gói giá', to: '/admin/bang-gia' },
  { key: 'services', label: 'dịch vụ', to: '/admin/bang-gia' },
  { key: 'coaches', label: 'huấn luyện viên', to: '/admin/huan-luyen-vien' },
  { key: 'classSlots', label: 'lớp hằng tuần', to: '/admin/lich-tap' },
  { key: 'classTypes', label: 'loại lớp', to: '/admin/lich-tap' },
  { key: 'media', label: 'ảnh', to: '/admin/anh' },
  { key: 'socialPosts', label: 'bài đăng', to: '/admin/tin-tuc' },
  { key: 'goals', label: 'mục tiêu', to: '/admin/bang-gia' },
  { key: 'faqs', label: 'câu hỏi', to: '/admin/bang-gia' },
]
const toCheck = computed(() => {
  const s = summary.value
  if (!s) return []
  return checklist
    .map(c => ({ ...c, n: s.toConfirm[c.key] ?? 0 }))
    .filter(c => c.n > 0)
    .map(c => ({ ...c, text: c.key === 'settings' ? c.label : `${c.n} ${c.label}` }))
})
const progress = computed(() => {
  const s = summary.value
  if (!s) return { pct: 0, left: 0, total: 0 }
  const keys = Object.keys(s.totals)
  const total = keys.reduce((n, k) => n + (s.totals[k] ?? 0), 0)
  const left = keys.reduce((n, k) => n + Math.min(s.toConfirm[k] ?? 0, s.totals[k] ?? 0), 0)
  return { pct: total ? Math.round((1 - left / total) * 100) : 100, left, total }
})

// ── Shortcuts ("Xem trang web" already sits in the sidebar) ──
const quick = [
  { to: '/admin/anh', icon: 'ph:camera-plus-duotone', label: 'Thêm ảnh' },
  { to: '/admin/bang-gia', icon: 'ph:currency-circle-dollar-duotone', label: 'Đổi giá' },
  { to: '/admin/lich-tap', icon: 'ph:calendar-plus-duotone', label: 'Sửa lịch tập' },
  { to: '/admin/tin-tuc', icon: 'ph:share-network-duotone', label: 'Đăng bài mạng XH' },
  { to: '/admin/thong-tin', icon: 'ph:megaphone-simple-duotone', label: 'Đăng thông báo' },
  { to: '/admin/bao-cao', icon: 'ph:file-xls-duotone', label: 'Báo cáo & Excel' },
]

// ── This week on the website ──
const hasTraffic = computed(() => !!stats.value && (stats.value.pageViews + stats.value.contactClicks + stats.value.totalEnquiries) > 0)
const delta = computed(() => {
  const s = stats.value
  if (!s) return ''
  if (!s.previousPageViews) return s.pageViews ? 'tuần đầu có số liệu' : ''
  const d = Math.round(((s.pageViews - s.previousPageViews) / s.previousPageViews) * 100)
  return d === 0 ? 'bằng tuần trước' : `${d > 0 ? '+' : ''}${d}% so với tuần trước`
})

// ── Recent changes ──
const areaLabels: Record<string, string> = {
  'settings': 'Thông tin chung', 'coaches': 'Huấn luyện viên', 'services': 'Dịch vụ', 'plans': 'Bảng giá', 'goals': 'Mục tiêu',
  'faqs': 'Câu hỏi', 'class-types': 'Loại lớp', 'class-slots': 'Lịch tập', 'class-exceptions': 'Lịch tập', 'special-hours': 'Ngày đặc biệt',
  'reviews': 'Đánh giá', 'media': 'Ảnh', 'social-posts': 'Bài đăng & mạng XH', 'reports': 'Báo cáo email',
  'email': 'Cài đặt email', 'inbound-email': 'Email đến', 'security': 'Bảo mật', 'accounts': 'Tài khoản',
}
const actionLabels: Record<string, string> = { added: 'Thêm', updated: 'Sửa', deleted: 'Xóa', reordered: 'Đổi thứ tự', forwarded: 'Chuyển tiếp' }
const ago = (iso: string) => {
  const m = (Date.now() - new Date(iso).getTime()) / 60_000
  return m < 1 ? 'vừa xong' : m < 60 ? `${Math.floor(m)} phút trước` : m < 1440 ? `${Math.floor(m / 60)} giờ trước` : `${Math.floor(m / 1440)} ngày trước`
}

const inspector = useInspector()
watchEffect(() => {
  inspector.value = {
    previewPath: '/',
    previewLabel: 'trang chủ',
    stats: summary.value ? [{ label: 'Nội dung đã kiểm tra', value: progress.value.total - progress.value.left, total: progress.value.total }] : [],
    selected: null,
    tips: ['Mỗi thay đổi hiện lên trang web ngay sau khi lưu.', 'Chưa chắc chỗ nào? Bấm "Báo lỗi" ở thanh dưới cùng để hỏi người phát triển.'],
  }
})
</script>

<template>
  <div class="page">
    <header class="page__head welcome">
      <SeasonLayer v-if="site && season" :theme="season.theme" :season="season.key" :falling="season.look?.falling ?? true" />
      <UserAvatar :avatar="me?.avatar" class="welcome__avatar" />
      <div>
        <h1>{{ greeting }}{{ me?.name ? `, ${me.name}` : '' }}</h1>
        <p class="muted cap">{{ dateLabel }}</p>
      </div>
    </header>

    <!-- Shortcuts: a toolbar right under the greeting -->
    <nav class="quick" aria-label="Làm nhanh">
      <NuxtLink v-for="q in quick" :key="q.label" :to="q.to" class="quick__item"><Icon :name="q.icon" /> {{ q.label }}</NuxtLink>
    </nav>

    <!-- Two columns that flow on their own, so a short panel never leaves a gap beside a tall one -->
    <div class="cols">
      <div class="col">
        <!-- Today -->
        <section class="panel o-today">
          <div class="panel__head">
            <h2><Icon name="ph:sun-horizon-duotone" /> Hôm nay</h2>
            <span class="today__hours"><Icon name="ph:clock-duotone" /> {{ hours ?? '…' }}</span>
          </div>

          <ul v-if="todayClasses.length" class="classes">
            <li v-for="c in todayClasses" :key="`${c.slotId}-${c.start}`" :class="{ 'is-off': c.status === 'Cancelled' }">
              <i :style="{ background: typeOf(c.classTypeId)?.color }" />
              <strong>{{ c.start.slice(0, 5) }}</strong> {{ classLabel(c) }}
              <span class="muted">{{ coachName(c.coachId) }}</span>
              <span v-if="c.status === 'Cancelled'" class="chip chip--off">Huỷ</span>
              <span v-else-if="c.status === 'Changed'" class="chip chip--warn">Đổi lịch</span>
            </li>
          </ul>
          <template v-else-if="week">
            <template v-if="nextClasses.length">
              <p class="sub">Hôm nay không có lớp nhóm. Lớp sắp tới:</p>
              <ul class="classes">
                <li v-for="c in nextClasses" :key="`${c.slotId}-${c.date}`">
                  <i :style="{ background: typeOf(c.classTypeId)?.color }" />
                  <span class="classes__day">{{ dayShort(c.date) }}</span>
                  <strong>{{ c.start.slice(0, 5) }}</strong> {{ classLabel(c) }}
                  <span class="muted">{{ coachName(c.coachId) }}</span>
                </li>
              </ul>
            </template>
            <AdminEmpty v-else icon="ph:calendar-blank-duotone" title="Không có lớp nhóm trong 7 ngày tới" text="Buổi tập 1-1 vẫn diễn ra như thường. Lớp nhóm hằng tuần thêm ở trang Lịch tập." />
          </template>
          <p v-else class="muted">Đang tải…</p>
          <NuxtLink to="/admin/lich-tap" class="more">Mở lịch tập →</NuxtLink>
        </section>

        <!-- Website this week -->
        <section class="panel o-web">
          <div class="panel__head">
            <h2><Icon name="ph:chart-line-up-duotone" /> Trang web 7 ngày qua</h2>
            <NuxtLink to="/admin/bao-cao" class="more">Chi tiết →</NuxtLink>
          </div>
          <template v-if="stats">
            <template v-if="hasTraffic">
              <dl class="nums">
                <div><dt>Lượt xem trang</dt><dd>{{ stats.pageViews }}</dd><small class="muted">{{ delta }}</small></div>
                <div><dt>Bấm liên hệ</dt><dd>{{ stats.contactClicks }}</dd><small class="muted">Zalo, gọi, mở form…</small></div>
                <div><dt>Khách hỏi tư vấn</dt><dd>{{ stats.totalEnquiries }}</dd><small class="muted">{{ stats.joinedEnquiries }} đã đăng ký tập</small></div>
              </dl>
              <p v-if="stats.topPages.length" class="muted top">Xem nhiều: {{ stats.topPages.slice(0, 3).map(p => `${p.name} (${p.count})`).join(' · ') }}</p>
              <p v-if="stats.spamBlockedInPeriod" class="muted top"><Icon name="ph:shield-check-duotone" /> Đã chặn {{ stats.spamBlockedInPeriod }} tin rác trong 7 ngày qua.</p>
            </template>
            <AdminEmpty v-else icon="ph:chart-line-duotone" title="Chưa có lượt xem nào trong 7 ngày qua" text="Số liệu tự đếm mỗi khi có người mở trang web: không dùng cookie, không lưu tên hay số điện thoại của khách." />
          </template>
          <AdminEmpty v-else-if="statsFailed" icon="ph:cloud-warning-duotone" title="Chưa tải được số liệu" text="Thử tải lại trang sau ít phút. Nếu vẫn vậy, bấm “Báo lỗi” ở thanh dưới cùng." />
          <p v-else class="muted">Đang tải…</p>
        </section>
      </div>

      <div class="col">
        <!-- To do -->
        <section class="panel o-todo">
          <h2><Icon name="ph:list-checks-duotone" /> Việc cần làm</h2>
          <ul v-if="tasks.length" class="tasks">
            <li v-for="t in tasks" :key="t.text" :class="{ 'is-urgent': t.urgent }">
              <Icon :name="t.icon" class="tasks__icon" />
              <span>{{ t.text }}</span>
              <NuxtLink :to="t.to" class="tasks__go">{{ t.action }} →</NuxtLink>
            </li>
          </ul>
          <AdminEmpty v-else-if="summary && !toCheck.length" tone="good" icon="ph:check-circle-duotone" title="Không còn việc gì cần làm" text="Khách mới, đánh giá mới hay lỗi trang web sẽ hiện ở đây khi có." />
          <p v-else-if="!summary" class="muted">Đang tải…</p>

          <div v-if="toCheck.length" class="check">
            <div class="check__head">
              <span><Icon name="ph:seal-question-duotone" /> Nội dung cần kiểm tra</span>
              <span class="muted">Đã kiểm tra {{ progress.pct }}% · còn {{ progress.left }} mục</span>
            </div>
            <div class="bar" role="progressbar" :aria-valuenow="progress.pct" aria-valuemin="0" aria-valuemax="100"><i :style="{ width: `${progress.pct}%` }" /></div>
            <div class="check__chips">
              <NuxtLink v-for="c in toCheck" :key="c.key" :to="c.to" class="check__chip">{{ c.text }}</NuxtLink>
            </div>
            <p class="muted check__hint">Lấy từ Facebook / Google Maps hoặc viết tạm. Bấm "Đúng rồi" khi đã kiểm tra, hoặc sửa rồi lưu.</p>
          </div>
        </section>

        <!-- Recent changes -->
        <section class="panel o-changes">
          <h2><Icon name="ph:clock-counter-clockwise-duotone" /> Thay đổi gần đây</h2>
          <ul v-if="changes.length" class="changes">
            <li v-for="c in changes.slice(0, 6)" :key="c.id">
              <span class="chip">{{ actionLabels[c.action] ?? c.action }}</span>
              <span class="changes__what" :title="c.title ?? undefined">{{ areaLabels[c.area] ?? c.area }}<template v-if="c.title && c.title !== (areaLabels[c.area] ?? c.area)">: {{ c.title }}</template></span>
              <span class="muted changes__when">{{ ago(c.at) }}</span>
            </li>
          </ul>
          <AdminEmpty v-else-if="loaded" icon="ph:note-pencil-duotone" title="Chưa có thay đổi nào" text="Mỗi lần bạn lưu, một dòng sẽ hiện ở đây: sửa gì, lúc nào." />
          <p v-else class="muted">Đang tải…</p>
        </section>
      </div>
    </div>
  </div>
</template>

<style scoped>
.cap::first-letter { text-transform: uppercase; }
/* The greeting, with the season's artwork in its corner. Dark in both themes, like the photo it is drawn for. */
.welcome {
  position: relative; isolation: isolate; overflow: hidden; align-items: center; justify-content: start; flex-wrap: nowrap; column-gap: 1.1rem; min-height: 9.5rem; padding: 1.25rem 1.5rem;
  color: #f1ede4; background: linear-gradient(100deg, #17231d, #2a3c33); border: 1px solid var(--line); border-bottom: 2px solid var(--accent); border-radius: 8px;
}
.welcome__avatar { --avatar: 4rem; }
.welcome > div:last-child { max-width: calc(100% - 15rem); }
@media (max-width: 599px) { .welcome { padding: 1.1rem; } .welcome__avatar { --avatar: 2.75rem; align-self: start; } .welcome { column-gap: 0.8rem; } .welcome > div:last-child { max-width: calc(100% - 9.5rem); } .welcome h1 { font-size: 1.35rem; } }
.welcome .muted { color: #c3c9c0; }
.welcome :deep(.season__corner) { width: clamp(8rem, 22vw, 13.5rem); }
/* The tall ones, small enough that nothing hanging or flying is cut off. */
.welcome :deep(.season--men .season__corner) { width: clamp(7.5rem, 16vw, 9.5rem); }
.welcome :deep(.season--april30 .season__corner), .welcome :deep(.season--noel .season__corner) { width: clamp(8rem, 18vw, 11rem); }
.cols { display: grid; gap: 1.25rem; align-items: start; }
.col { display: grid; grid-template-columns: minmax(0, 1fr); gap: 1.25rem; align-content: start; min-width: 0; }
@media (min-width: 1000px) { .cols { grid-template-columns: repeat(2, minmax(0, 1fr)); } }
/* One column: what needs doing comes right after today. */
@media (max-width: 999px) {
  .col { display: contents; }
  .o-today { order: 1; } .o-todo { order: 2; } .o-web { order: 3; } .o-changes { order: 4; }
}

.today__hours { display: inline-flex; align-items: center; gap: 0.35rem; font-weight: 600; font-variant-numeric: tabular-nums; }
.sub { font-size: 0.88rem; color: var(--muted); margin-bottom: 0.35rem; }
.classes { list-style: none; margin: 0; padding: 0; display: grid; }
.classes li { display: flex; align-items: center; gap: 0.55rem; padding: 0.4rem 0; border-bottom: 1px dashed var(--line); font-size: 0.92rem; }
.classes li:last-child { border-bottom: 0; }
.classes li i { width: 0.55rem; height: 0.55rem; border-radius: 50%; flex-shrink: 0; }
.classes li.is-off { opacity: 0.6; text-decoration: line-through; }
.classes__day { min-width: 4.6rem; color: var(--muted); font-variant-numeric: tabular-nums; white-space: nowrap; }
.classes li strong { font-variant-numeric: tabular-nums; }
.classes li .muted { margin-left: auto; font-size: 0.85rem; text-align: right; }
.more { font-size: 0.9rem; justify-self: start; }

.tasks { list-style: none; margin: 0; padding: 0; display: grid; }
.tasks li { display: flex; align-items: center; gap: 0.65rem; padding: 0.55rem 0.25rem; border-bottom: 1px solid var(--line); }
.tasks li:last-child { border-bottom: 0; }
.tasks li.is-urgent { box-shadow: 3px 0 0 #c0392b inset; padding-left: 0.75rem; font-weight: 500; }
.tasks__icon { font-size: 1.25rem; color: var(--accent); flex-shrink: 0; }
.tasks li.is-urgent .tasks__icon { color: #c0392b; }
.tasks__go { margin-left: auto; white-space: nowrap; font-size: 0.9rem; font-weight: 500; }

.check { display: grid; gap: 0.55rem; padding: 0.85rem 0.9rem; border-radius: 8px; background: var(--bg-alt); }
.check__head { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 0.25rem 1rem; font-weight: 600; }
.check__head > span:first-child { display: inline-flex; align-items: center; gap: 0.4rem; }
.check__head .muted { font-weight: 400; font-size: 0.85rem; }
.check__chips { display: flex; flex-wrap: wrap; gap: 0.35rem; }
.check__chip {
  font-size: 0.82rem; text-decoration: none; padding: 0.2rem 0.6rem; border-radius: 999px; color: var(--text);
  background: var(--surface); border: 1px solid color-mix(in srgb, #b7791f 40%, var(--line));
}
.check__chip:hover { border-color: #b7791f; }
.check__hint { font-size: 0.8rem; }
.bar { height: 0.5rem; border-radius: 999px; background: var(--surface); border: 1px solid var(--line); overflow: hidden; }
.bar i { display: block; height: 100%; background: linear-gradient(90deg, var(--brand-hi), var(--accent)); transition: width 0.6s ease; }

.quick { display: flex; flex-wrap: wrap; gap: 0.4rem; }
.quick__item {
  display: inline-flex; align-items: center; gap: 0.4rem; padding: 0.4rem 0.75rem; text-decoration: none; font-size: 0.88rem;
  border: 1px solid var(--line); border-radius: 6px; background: var(--surface); color: var(--text);
}
.quick__item:hover { border-color: var(--accent); }
.quick__item .iconify { font-size: 1.15rem; color: var(--accent); }

.nums { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 0.75rem; margin: 0; }
.nums div { display: grid; gap: 0.1rem; padding: 0.6rem 0.75rem; border-radius: 6px; background: var(--bg-alt); }
.nums dt { font-size: 0.8rem; color: var(--muted); }
.nums dd { margin: 0; font-size: 1.6rem; font-weight: 700; font-variant-numeric: tabular-nums; line-height: 1.2; }
.nums small { font-size: 0.75rem; }
.top { font-size: 0.85rem; }

.changes { list-style: none; margin: 0; padding: 0; display: grid; grid-template-columns: minmax(0, 1fr); font-size: 0.9rem; }
.changes li { display: flex; align-items: center; gap: 0.5rem; padding: 0.35rem 0; border-bottom: 1px dashed var(--line); }
.changes li:last-child { border-bottom: 0; }
.changes__what { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.changes__when { margin-left: auto; white-space: nowrap; font-size: 0.8rem; }
@media (max-width: 560px) { .nums { grid-template-columns: 1fr; } }
</style>
