import { useEffect, useRef, type HTMLAttributes } from 'react'
import { elements, textOf } from './content'

/** Foco contido, Escape e devolucao de foco para os modais existentes. */
export function PoDialog({
  children,
  onDismiss,
  ...props
}: HTMLAttributes<HTMLDivElement> & { onDismiss?: () => void }) {
  const ref = useRef<HTMLDivElement>(null)
  const dismiss = useRef(onDismiss)
  useEffect(() => {
    dismiss.current = onDismiss
  }, [onDismiss])
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null
    const panel = ref.current
    const focusable = () =>
      Array.from(
        panel?.querySelectorAll<HTMLElement>(
          'button:not(:disabled),a[href],input:not(:disabled),select:not(:disabled),textarea:not(:disabled),[tabindex="0"]',
        ) ?? [],
      ).filter((node) => !node.hidden && node.getAttribute('aria-hidden') !== 'true')
    const initial = panel?.querySelector<HTMLElement>('[autofocus]') ?? focusable()[0] ?? panel
    initial?.focus()
    const keydown = (event: KeyboardEvent) => {
      const dialogs = document.querySelectorAll('[aria-modal="true"]')
      if (dialogs[dialogs.length - 1] !== panel) return
      if (event.key === 'Escape') {
        event.preventDefault()
        if (dismiss.current) dismiss.current()
        else
          panel
            ?.querySelector<HTMLButtonElement>(
              'button.modal-x,button.drawer-x,button[aria-label="Fechar"]',
            )
            ?.click()
      }
      if (event.key === 'Tab') {
        const controls = focusable()
        const first = controls[0],
          last = controls[controls.length - 1]
        if (!first) {
          event.preventDefault()
          panel?.focus()
        } else if (
          event.shiftKey &&
          (document.activeElement === first || !panel?.contains(document.activeElement))
        ) {
          event.preventDefault()
          last.focus()
        } else if (
          !event.shiftKey &&
          (document.activeElement === last || !panel?.contains(document.activeElement))
        ) {
          event.preventDefault()
          first.focus()
        }
      }
    }
    document.addEventListener('keydown', keydown)
    return () => {
      document.removeEventListener('keydown', keydown)
      if (previous?.isConnected) previous.focus()
    }
  }, [])
  const heading = elements(children)
    .flatMap((child) => elements(child.props.children))
    .find((child) => child.type === 'h1' || child.type === 'h2')
  return (
    <div
      {...props}
      ref={ref}
      role={props.role ?? 'dialog'}
      aria-modal="true"
      aria-label={props['aria-label'] ?? (heading ? textOf(heading.props.children) : 'Detalhes')}
      tabIndex={-1}
    >
      {children}
    </div>
  )
}
