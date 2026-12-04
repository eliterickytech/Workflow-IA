import { useEffect, useLayoutEffect, useRef, type ReactNode, type RefObject } from 'react'
import { createPortal } from 'react-dom'

/** Popover no mesmo escopo de tema do acionador, sem recorte por tabelas/modais. */
export function Popover({
  anchor,
  onClose,
  children,
  className = '',
}: {
  anchor: RefObject<HTMLElement | null>
  onClose: () => void
  children: ReactNode
  className?: string
}) {
  const ref = useRef<HTMLDivElement>(null)
  useLayoutEffect(() => {
    const target = anchor.current
    if (!target) return
    const rect = target.getBoundingClientRect()
    const width = Math.min(Math.max(rect.width, 280), window.innerWidth - 24)
    const below = window.innerHeight - rect.bottom - 16
    const above = rect.top - 16
    const height = Math.min(320, Math.max(below, above, 120))
    if (ref.current)
      Object.assign(ref.current.style, {
        left: `${Math.max(12, Math.min(rect.left, window.innerWidth - width - 12))}px`,
        top: `${below >= 180 || below >= above ? rect.bottom + 6 : Math.max(12, rect.top - height - 6)}px`,
        width: `${width}px`,
        maxHeight: `${height}px`,
      })
    ref.current?.querySelector<HTMLElement>('input,button,[tabindex="0"]')?.focus()
  }, [anchor])
  useEffect(() => {
    const close = (event: PointerEvent) => {
      if (
        !ref.current?.contains(event.target as Node) &&
        !anchor.current?.contains(event.target as Node)
      )
        onClose()
    }
    const escape = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault()
        event.stopImmediatePropagation()
        onClose()
        const trigger =
          anchor.current?.querySelector<HTMLElement>('.po-actions-toggle') ??
          anchor.current?.querySelector<HTMLElement>('button,select')
        trigger?.focus()
      }
    }
    const resize = () => onClose()
    document.addEventListener('pointerdown', close)
    document.addEventListener('keydown', escape, true)
    window.addEventListener('resize', resize)
    return () => {
      document.removeEventListener('pointerdown', close)
      document.removeEventListener('keydown', escape, true)
      window.removeEventListener('resize', resize)
    }
  }, [anchor, onClose])
  const scope = anchor.current?.closest('.rt-app,.login-screen') ?? document.body
  return createPortal(
    <div ref={ref} className={`po-popover ${className}`}>
      {children}
    </div>,
    scope,
  )
}
