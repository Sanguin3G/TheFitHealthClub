import { useConfirm } from 'primevue/useconfirm'

/**
 * How saving works in the admin, so it never has to be guessed:
 * - Settings on a page wait for "Lưu". One bar at the bottom of the screen (layouts/admin.vue) shows as soon as something
 *   changed, the same on every page. No save buttons in the page itself.
 * - Pop-ups have Lưu and Huỷ at their bottom edge, always in sight. Closing one with edits in it asks first (useDraft).
 * - Switches, arrows and buttons in a list save at once and say "Đã lưu".
 */
interface Unsaved {
  dirty: Readonly<Ref<boolean>>
  saving: Readonly<Ref<boolean>>
  save: () => Promise<boolean>
  discard: () => void
  /** Asks first when something isn't saved. False = stay here. */
  leave: () => Promise<boolean>
}

const current = shallowRef<Unsaved | null>(null)
/** The open page's unsaved settings, for the bar in the layout. */
export const useSaveBar = () => current

/**
 * Watches a page's settings. Call `mark` once they are loaded. `persist` sends them and returns them the way the server
 * kept them (it throws when that fails). It must not write to `form` itself: something may have been typed meanwhile.
 */
export function useUnsaved<T>(form: Ref<T>, persist: () => Promise<T>) {
  const confirm = useConfirm()
  const saving = ref(false)
  const saved = ref<string>()
  const dirty = computed(() => saved.value !== undefined && JSON.stringify(form.value) !== saved.value)
  const mark = () => { saved.value = JSON.stringify(form.value) }

  async function save() {
    if (saving.value) return false
    saving.value = true
    const sent = JSON.stringify(form.value)
    try {
      const kept = await persist()
      if (JSON.stringify(form.value) === sent) {
        form.value = kept
        mark()
      }
      else { saved.value = sent } // changed again while saving: those edits stay, still marked unsaved
      return !dirty.value
    }
    catch { return false } // useAdminApi has already said why; the edits stay on the page
    finally { saving.value = false }
  }
  const discard = () => { if (saved.value !== undefined) form.value = JSON.parse(saved.value) }
  const leave = () => new Promise<boolean>((resolve) => {
    if (!dirty.value) return resolve(true)
    confirm.require({
      header: 'Có thay đổi chưa lưu',
      message: 'Bạn muốn lưu lại trước khi rời trang này?',
      acceptProps: { label: 'Lưu rồi đi tiếp' },
      rejectProps: { label: 'Bỏ thay đổi', severity: 'secondary', outlined: true },
      accept: async () => resolve(await save()),
      reject: () => { discard(); resolve(true) },
      onHide: () => resolve(false), // closed without choosing: stay
    })
  })

  // An ended session goes to the login page by itself; asking there would only offer a save that can't work.
  onBeforeRouteLeave(to => to.path === '/admin/login' || leave())
  useEventListener('beforeunload', (e: BeforeUnloadEvent) => { if (dirty.value) e.preventDefault() })

  const me: Unsaved = { dirty, saving, save, discard, leave }
  onMounted(() => { current.value = me })
  onBeforeUnmount(() => { if (current.value === me) current.value = null })
  return { ...me, mark }
}

/**
 * A pop-up editor: null while closed, the copy being edited while open. Returns `close`, for Huỷ, the X and Esc:
 * it asks first when something was typed, so edits never vanish without a word. Saving sets the draft to null itself.
 */
export function useDraft<T>(draft: Ref<T | null>) {
  const confirm = useConfirm()
  let opened = ''
  watch(draft, (now, before) => { if (now && !before) opened = JSON.stringify(now) })
  const dirty = () => !!draft.value && JSON.stringify(draft.value) !== opened
  const ask = () => new Promise<boolean>((resolve) => {
    if (!dirty()) return resolve(true)
    confirm.require({
      header: 'Bỏ những gì vừa sửa?',
      message: 'Thay đổi trong khung này chưa được lưu.',
      acceptProps: { label: 'Tiếp tục sửa' },
      rejectProps: { label: 'Bỏ thay đổi', severity: 'secondary', outlined: true },
      accept: () => resolve(false),
      reject: () => resolve(true),
      onHide: () => resolve(false),
    })
  })
  onBeforeRouteLeave(to => to.path === '/admin/login' || ask())
  useEventListener('beforeunload', (e: BeforeUnloadEvent) => { if (dirty()) e.preventDefault() })
  return async () => { if (await ask()) draft.value = null }
}
