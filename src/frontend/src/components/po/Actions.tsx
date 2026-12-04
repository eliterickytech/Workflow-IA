import { useRef, useState, type HTMLAttributes } from 'react'
import { Popover } from './Popover'

export function PoActions({ children, className = '', ...props }: HTMLAttributes<HTMLDivElement>) {
  const anchor = useRef<HTMLDivElement>(null)
  const [open, setOpen] = useState(false)
  return (
    <div {...props} className={`po-actions ${className}`} ref={anchor}>
      <div className={`po-actions-inline ${className}`}>{children}</div>
      <button
        type="button"
        className="po-actions-toggle po-button"
        aria-label="Ações da linha"
        aria-expanded={open}
        onClick={() => setOpen(!open)}
      >
        <i className="fa-solid fa-ellipsis-vertical" aria-hidden="true" />
      </button>
      {open && (
        <Popover anchor={anchor} onClose={() => setOpen(false)} className="po-action-menu">
          <div
            role="group"
            aria-label="Ações da linha"
            onClick={(event) => {
              if ((event.target as HTMLElement).closest('button:not(:disabled),a')) {
                anchor.current?.querySelector<HTMLButtonElement>('.po-actions-toggle')?.focus()
                setOpen(false)
              }
            }}
          >
            {children}
          </div>
        </Popover>
      )}
    </div>
  )
}
