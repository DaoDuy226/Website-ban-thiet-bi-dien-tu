import { useEffect, useId, useRef, useState } from 'react'
import { createPopper } from '@popperjs/core'
import { Info } from 'lucide-react'

function SpecTooltip({ label, placement = 'top-start', size = 14, text }) {
  const [open, setOpen] = useState(false)
  const triggerRef = useRef(null)
  const popoverRef = useRef(null)
  const tooltipId = useId()

  useEffect(() => {
    if (!open || !triggerRef.current || !popoverRef.current) return undefined

    const instance = createPopper(triggerRef.current, popoverRef.current, {
      placement,
      strategy: 'fixed',
      modifiers: [
        { name: 'offset', options: { offset: [0, 10] } },
        { name: 'preventOverflow', options: { padding: 12, altAxis: true, tether: false } },
        {
          name: 'flip',
          options: {
            fallbackPlacements: [
              'bottom-start',
              'top-start',
              'bottom',
              'top',
              'bottom-end',
              'top-end',
              'left',
              'right',
            ],
          },
        },
      ],
    })

    function handleOutside(event) {
      if (
        triggerRef.current?.contains(event.target) ||
        popoverRef.current?.contains(event.target)
      ) {
        return
      }
      setOpen(false)
    }

    function handleKeyDown(event) {
      if (event.key === 'Escape') setOpen(false)
    }

    document.addEventListener('mousedown', handleOutside)
    window.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('mousedown', handleOutside)
      window.removeEventListener('keydown', handleKeyDown)
      instance.destroy()
    }
  }, [open, placement])

  if (!text) return null

  return (
    <span className="spec-popper-anchor">
      <button
        aria-controls={open ? tooltipId : undefined}
        aria-describedby={open ? tooltipId : undefined}
        aria-expanded={open}
        aria-label={`Giải thích ${label}`}
        className={`spec-info-trigger ${open ? 'is-open' : ''}`}
        onClick={() => setOpen((prev) => !prev)}
        ref={triggerRef}
        type="button"
      >
        <Info size={size} />
      </button>
      {open && (
        <div className="spec-popper-box" id={tooltipId} ref={popoverRef} role="tooltip">
          <div className="spec-popper-title">{label}</div>
          <p className="spec-popper-text">{text}</p>
          <div className="spec-popper-arrow" data-popper-arrow="" />
        </div>
      )}
    </span>
  )
}

export default SpecTooltip
