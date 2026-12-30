import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'

/** One editable list from the admin API: load, save (create or update), delete with confirmation, reorder. */
export function useCrud<T extends { id: number }>(path: string) {
  const api = useAdminApi()
  const confirm = useConfirm()
  const toast = useToast()
  const items = ref<T[]>([]) as Ref<T[]>
  const loading = ref(false)

  async function load() {
    loading.value = true
    try { items.value = await api.get<T[]>(path) }
    finally { loading.value = false }
  }

  async function save(item: T): Promise<T> {
    const saved = item.id
      ? await api.put<T>(`${path}/${item.id}`, item)
      : await api.post<T>(path, item)
    const i = items.value.findIndex(x => x.id === saved.id)
    if (i >= 0) items.value.splice(i, 1, saved)
    else items.value.push(saved)
    toast.add({ severity: 'success', summary: 'Đã lưu', life: 2500 })
    return saved
  }

  function remove(item: T, label: string): Promise<boolean> {
    return new Promise((resolve) => {
      confirm.require({
        header: 'Xóa mục này?',
        message: `"${label}" sẽ bị xóa khỏi trang web. Không thể hoàn tác.`,
        acceptProps: { label: 'Xóa', severity: 'danger' },
        rejectProps: { label: 'Huỷ', severity: 'secondary', outlined: true },
        accept: async () => {
          await api.del(`${path}/${item.id}`)
          items.value = items.value.filter(x => x.id !== item.id)
          toast.add({ severity: 'success', summary: 'Đã xóa', life: 2500 })
          resolve(true)
        },
        reject: () => resolve(false),
      })
    })
  }

  /** Moves an item up (-1) or down (+1) within `list` and saves the new order. */
  async function move(list: T[], item: T, step: -1 | 1) {
    const i = list.indexOf(item)
    const j = i + step
    if (j < 0 || j >= list.length) return
    const reordered = [...list]
    ;[reordered[i], reordered[j]] = [reordered[j]!, reordered[i]!]
    await api.post(`${path}/order`, reordered.map(x => x.id))
    reordered.forEach((x, k) => { (x as { sortOrder?: number }).sortOrder = k + 1 })
    items.value = [...items.value].sort((a, b) =>
      ((a as { sortOrder?: number }).sortOrder ?? 0) - ((b as { sortOrder?: number }).sortOrder ?? 0))
    toast.add({ severity: 'success', summary: 'Đã lưu thứ tự', life: 1500 })
  }

  /** "Đúng rồi": the owner checked a seeded item and it's correct. */
  async function confirmItem(item: T) {
    await save({ ...item, needsConfirmation: false })
  }

  /** Copy for an edit dialog. Opening an item to edit counts as checking it, so the flag starts cleared. */
  function draft(item: T): T {
    const copy = JSON.parse(JSON.stringify(item)) as T & { needsConfirmation?: boolean }
    if ('needsConfirmation' in copy) copy.needsConfirmation = false
    return copy
  }

  return { items, loading, load, save, remove, move, confirm: confirmItem, draft }
}
