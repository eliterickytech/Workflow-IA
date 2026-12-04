import { PoButton } from '../po/Controls'
import { PoDialog } from '../po/Dialog'
import { createContext, useCallback, useContext, useRef, useState, type ReactNode } from 'react'
import '../../styles/feedback.css'

type ToastVariant = 'success' | 'error' | 'info' | 'warn'

interface ToastItem {
  id: number
  variant: ToastVariant
  title: string
  message?: string
  leaving?: boolean
}

interface ToastApi {
  show: (variant: ToastVariant, title: string, message?: string) => void
  success: (title: string, message?: string) => void
  error: (title: string, message?: string) => void
  info: (title: string, message?: string) => void
  warn: (title: string, message?: string) => void
}

const ToastContext = createContext<ToastApi | null>(null)

const TOAST_ICON: Record<ToastVariant, string> = {
  success: 'fa-circle-check',
  error: 'fa-circle-xmark',
  info: 'fa-circle-info',
  warn: 'fa-triangle-exclamation',
}

export function useToast(): ToastApi {
  const ctx = useContext(ToastContext)
  if (!ctx) throw new Error('useToast precisa do <FeedbackProvider> no App')
  return ctx
}

export interface ConfirmOptions {
  title: string
  message: ReactNode
  confirmLabel?: string
  cancelLabel?: string
  /** warn = acao com ressalva (âmbar) · danger = destrutiva (vermelho). */
  tone?: 'default' | 'warn' | 'danger'
  icon?: string
}

type ConfirmFn = (opts: ConfirmOptions) => Promise<boolean>

const ConfirmContext = createContext<ConfirmFn | null>(null)

export function useConfirm(): ConfirmFn {
  const ctx = useContext(ConfirmContext)
  if (!ctx) throw new Error('useConfirm precisa do <FeedbackProvider> no App')
  return ctx
}

export function FeedbackProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastItem[]>([])
  const nextId = useRef(1)

  const dismiss = useCallback((id: number) => {
    setToasts((t) => t.map((x) => (x.id === id ? { ...x, leaving: true } : x)))
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), 220)
  }, [])

  const show = useCallback((variant: ToastVariant, title: string, message?: string) => {
    const id = nextId.current++
    setToasts((t) => [...t, { id, variant, title, message }])
    setTimeout(() => dismiss(id), variant === 'error' ? 8000 : 5000)
  }, [dismiss])

  const api = useRef<ToastApi>({
    show,
    success: (t, m) => show('success', t, m),
    error: (t, m) => show('error', t, m),
    info: (t, m) => show('info', t, m),
    warn: (t, m) => show('warn', t, m),
  })
  api.current.show = show
  api.current.success = (t, m) => show('success', t, m)
  api.current.error = (t, m) => show('error', t, m)
  api.current.info = (t, m) => show('info', t, m)
  api.current.warn = (t, m) => show('warn', t, m)

  const [confirmState, setConfirmState] = useState<
    (ConfirmOptions & { resolve: (v: boolean) => void }) | null
  >(null)

  const confirm = useCallback<ConfirmFn>((opts) =>
    new Promise<boolean>((resolve) => setConfirmState({ ...opts, resolve })), [])

  const answer = (v: boolean) => {
    confirmState?.resolve(v)
    setConfirmState(null)
  }

  return (
    <ToastContext.Provider value={api.current}>
      <ConfirmContext.Provider value={confirm}>
        {children}

        <div className="toast-stack" role="status" aria-live="polite">
          {toasts.map((t) => (
            <div key={t.id} className={`toast toast-${t.variant}${t.leaving ? ' leaving' : ''}`}>
              <i className={`fa-solid ${TOAST_ICON[t.variant]} toast-ic`}></i>
              <div className="toast-body">
                <b>{t.title}</b>
                {t.message && <span>{t.message}</span>}
              </div>
              <PoButton className="toast-close" onClick={() => dismiss(t.id)} aria-label="Fechar">
                <i className="fa-solid fa-xmark"></i>
              </PoButton>
            </div>
          ))}
        </div>

        {confirmState && (
          <div className="cfm-scrim" onClick={() => answer(false)}>
            <PoDialog className={`cfm-modal tone-${confirmState.tone ?? 'default'}`} onDismiss={() => answer(false)} aria-label={confirmState.title} onClick={(e) => e.stopPropagation()} role="alertdialog" aria-modal="true">
              <div className="cfm-ic">
                <i className={`fa-solid ${confirmState.icon ?? (confirmState.tone === 'danger' ? 'fa-triangle-exclamation' : confirmState.tone === 'warn' ? 'fa-circle-exclamation' : 'fa-circle-question')}`}></i>
              </div>
              <b className="cfm-title">{confirmState.title}</b>
              <div className="cfm-msg">{confirmState.message}</div>
              <div className="cfm-actions">
                <PoButton className="btn-mini ghost" onClick={() => answer(false)}>
                  {confirmState.cancelLabel ?? 'Não'}
                </PoButton>
                <PoButton className="btn-mini brand" onClick={() => answer(true)} autoFocus>
                  {confirmState.confirmLabel ?? 'Sim'}
                </PoButton>
              </div>
            </PoDialog>
          </div>
        )}
      </ConfirmContext.Provider>
    </ToastContext.Provider>
  )
}
