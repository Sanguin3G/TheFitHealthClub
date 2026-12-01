<script setup lang="ts">
// "Cần kiểm tra" + a one-click "Đúng rồi": content seeded from Facebook / Google Maps that the owner should check.
// Clicking confirms it as correct; editing and saving the item also confirms it.
const emit = defineEmits<{ confirm: [] }>()
const busy = ref(false)
async function onClick() {
  busy.value = true
  try { emit('confirm') }
  finally { setTimeout(() => { busy.value = false }, 600) }
}
</script>

<template>
  <span class="cc">
    <span class="chip chip--warn" title="Lấy từ Facebook / Google Maps hoặc viết tạm, chưa được bạn kiểm tra. Vẫn hiện trên trang. Bấm “Đúng rồi” khi đã kiểm tra, hoặc sửa rồi lưu.">Cần kiểm tra</span>
    <button type="button" class="cc__ok" :disabled="busy" title="Tôi đã kiểm tra, thông tin này đúng" @click.stop="onClick">
      <Icon name="ph:check-bold" /> Đúng rồi
    </button>
  </span>
</template>

<style scoped>
.cc { display: inline-flex; align-items: center; gap: 0.3rem; margin-left: 0.35rem; vertical-align: middle; }
.cc .chip { margin: 0; }
.cc__ok {
  display: inline-flex; align-items: center; gap: 0.2rem; font: inherit; font-size: 0.75rem; font-weight: 500; cursor: pointer;
  color: #2d6a4b; background: color-mix(in srgb, #2d7a55 10%, transparent); border: 1px solid color-mix(in srgb, #2d7a55 35%, transparent);
  border-radius: 999px; padding: 0.05rem 0.5rem;
}
.cc__ok:hover { background: color-mix(in srgb, #2d7a55 18%, transparent); }
html.dark .cc__ok { color: #8fd1ae; }
</style>
