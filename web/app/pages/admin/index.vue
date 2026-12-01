<script setup lang="ts">
import type { AdminSummary } from '~/types/admin'

definePageMeta({ layout: 'admin', middleware: 'admin', i18n: false })

const api = useAdminApi()
const summary = ref<AdminSummary>()
onMounted(async () => { summary.value = await api.get<AdminSummary>('summary') })

const sections = [
  { key: 'settings', to: '/admin/thong-tin', label: 'Thông tin chung', icon: 'ph:storefront-duotone' },
  { key: 'media', to: '/admin/anh', label: 'Ảnh', icon: 'ph:images-duotone' },
  { key: 'coaches', to: '/admin/huan-luyen-vien', label: 'Huấn luyện viên', icon: 'ph:user-circle-duotone' },
  { key: 'services', to: '/admin/bang-gia', label: 'Dịch vụ', icon: 'ph:tag-duotone' },
  { key: 'plans', to: '/admin/bang-gia', label: 'Gói tập & giá', icon: 'ph:currency-circle-dollar-duotone' },
  { key: 'classTypes', to: '/admin/lich-tap', label: 'Loại lớp', icon: 'ph:person-simple-tai-chi-duotone' },
  { key: 'classSlots', to: '/admin/lich-tap', label: 'Lịch hằng tuần', icon: 'ph:calendar-dots-duotone' },
  { key: 'reviews', to: '/admin/danh-gia', label: 'Đánh giá', icon: 'ph:star-duotone' },
] as const

const pending = computed(() => sections.filter(s => (summary.value?.toConfirm[s.key] ?? 0) > 0))
</script>

<template>
  <div class="page">
    <header class="page__head">
      <h1>Tổng quan</h1>
      <p class="muted">Nội dung ban đầu được lấy từ Facebook và Google Maps của phòng tập. Mục nào đánh dấu "cần xác nhận" thì nên kiểm tra lại.</p>
    </header>

    <section class="panel">
      <h2><Icon name="ph:seal-warning-duotone" /> Cần xác nhận</h2>
      <p v-if="summary && !pending.length" class="muted">Tất cả nội dung đã được xác nhận.</p>
      <table v-else class="list">
        <tbody>
          <tr v-for="s in pending" :key="s.key">
            <td><Icon :name="s.icon" /> {{ s.label }}</td>
            <td class="num">{{ summary?.toConfirm[s.key] }} mục</td>
            <td class="num"><NuxtLink :to="s.to">Kiểm tra <Icon name="ph:arrow-right" /></NuxtLink></td>
          </tr>
        </tbody>
      </table>
    </section>

    <section v-if="summary" class="panel">
      <h2><Icon name="ph:chart-bar-duotone" /> Đang có trên trang</h2>
      <ul class="totals">
        <li><strong>{{ summary.totals.coaches }}</strong> huấn luyện viên</li>
        <li><strong>{{ summary.totals.plans }}</strong> gói tập</li>
        <li><strong>{{ summary.totals.classSlots }}</strong> lớp mỗi tuần</li>
        <li><strong>{{ summary.totals.reviews }}</strong> đánh giá</li>
        <li><strong>{{ summary.totals.media }}</strong> ảnh</li>
      </ul>
    </section>
  </div>
</template>
