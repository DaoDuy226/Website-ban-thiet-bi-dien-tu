import { useEffect } from 'react'

const selector = 'button:not(:disabled), a[href], input:not(:disabled), select:not(:disabled), textarea:not(:disabled), [tabindex]:not([tabindex="-1"])'

export function useDialogFocus(ref, open = true) {
  useEffect(() => {
    const dialog = ref.current
    if (!open || !dialog) return
    const opener = document.activeElement
    const overflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    const focusable = () => [...dialog.querySelectorAll(selector)].filter((element) => element.getClientRects().length)
    const initialFocus = focusable()[0] ?? dialog
    initialFocus.focus()

    function trapTab(event) {
      if (event.key !== 'Tab') return
      const items = focusable()
      const first = items[0] ?? dialog
      const last = items.at(-1) ?? dialog
      if (!dialog.contains(document.activeElement) || document.activeElement === (event.shiftKey ? first : last)) {
        event.preventDefault()
        const target = event.shiftKey ? last : first
        target.focus()
      }
    }

    document.addEventListener('keydown', trapTab)
    return () => {
      document.removeEventListener('keydown', trapTab)
      document.body.style.overflow = overflow
      if (opener?.isConnected) opener.focus()
    }
  }, [open, ref])
}
