/** Opens the "Báo lỗi" dialog from anywhere (footer, error page), optionally with the error's reference code. */
export function useReport() {
  const state = useState('report-dialog', () => ({ open: false, errorCode: '' }))
  return {
    state,
    open: (errorCode = '') => { state.value = { open: true, errorCode } },
    close: () => { state.value.open = false },
  }
}
