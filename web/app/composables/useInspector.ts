import type { LocalizedText } from '~/types/site'

/** One progress bar in the inspector, e.g. "Đã xác nhận 6/12". Clicking can filter the page's list. */
export interface InspectorStat { label: string, value: number, total: number, onClick?: () => void }
export interface InspectorField { label: string, value: string }

/** Details of the row the owner clicked, shown without opening a dialog. */
export interface InspectorSelection {
  title: string
  subtitle?: string
  image?: string | null
  fields: InspectorField[]
  isVisible?: boolean
  needsConfirmation?: boolean
  onToggleVisible?: () => void
  onToggleConfirm?: () => void
  onEdit?: () => void
}

export interface InspectorState {
  /** Public page this admin page edits, e.g. "/bang-gia". */
  previewPath?: string
  previewLabel?: string
  stats: InspectorStat[]
  selected: InspectorSelection | null
  tips: string[]
}

/** The right-hand panel's content. Each admin page fills it; the layout clears it on navigation. */
export function useInspector() {
  return useState<InspectorState>('admin-inspector', () => ({ stats: [], selected: null, tips: [] }))
}

/** Share of texts that also have English / Chinese, for the translation bars. */
export function translationStats(texts: (LocalizedText | null | undefined)[]): InspectorStat[] {
  const filled = texts.filter(t => t?.vi?.trim())
  const has = (k: 'en' | 'zh') => filled.filter(t => t?.[k]?.trim()).length
  return filled.length
    ? [
        { label: 'Bản dịch English', value: has('en'), total: filled.length },
        { label: 'Bản dịch 中文', value: has('zh'), total: filled.length },
      ]
    : []
}
