/** What the admin should look at: drives the sidebar badges and the dashboard. Refreshed every minute and after each save. */
export interface AdminSummary {
  toConfirm: Record<string, number>
  totals: Record<string, number>
  newRequests: number
  newReports: number
  /** Emails to lienhe@ held back or not forwarded: the owner decides. */
  newInbound: number
  pendingReviews: number
  unreadAlerts: number
  urgentAlerts: number
}

export function useAdminCounts() {
  const api = useAdminApi()
  const summary = useState<AdminSummary | null>('admin-summary', () => null)

  async function refresh() {
    try { summary.value = await api.get<AdminSummary>('summary') }
    catch { /* the toast already explained it */ }
  }
  return { summary, refresh }
}
