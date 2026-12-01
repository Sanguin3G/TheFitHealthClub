/** Opens the "Hỏi tư vấn" dialog from anywhere (pricing sections, the phone contact bar), optionally about one topic. */
export function useAsk() {
  const state = useState('ask-dialog', () => ({ open: false, topic: '' }))
  return {
    state,
    open: (topic = '') => { state.value = { open: true, topic } },
    close: () => { state.value.open = false },
  }
}
