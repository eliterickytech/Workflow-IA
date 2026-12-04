import { PoButton } from '../po/Controls'
import { PoDialog } from '../po/Dialog'
import type { ReactNode } from 'react'
import '../../styles/side-drawer.css'

type Props = {
  /** Nome acessivel do dialogo. */
  ariaLabel: string
  /** Conteudo do cabecalho, antes do botao de fechar (icone, titulo, subtitulo). */
  head: ReactNode
  onClose: () => void
  /** Corpo do painel; use `.drawer-scroll` para a area rolavel. */
  children: ReactNode
}

/**
 * Painel lateral que entra pela direita (Auditoria, Eficiencia MongoDB...): fecha no X, no Esc e no
 * clique fora; e um `role="dialog"` com foco inicial no botao de fechar e foco devolvido ao sair.
 */
export function SideDrawer({ ariaLabel, head, onClose, children }: Props) {
  return (
    <div className="drawer-scrim" onClick={onClose}>
      <PoDialog className="drawer" onDismiss={onClose} onClick={(e) => e.stopPropagation()} aria-label={ariaLabel}>
        <div className="drawer-head">
          {head}
          <PoButton type="button" className="drawer-x" onClick={onClose} aria-label="Fechar">
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>
        {children}
      </PoDialog>
    </div>
  )
}
