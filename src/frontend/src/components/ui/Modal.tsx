import { PoDialog } from '../po/Dialog'
import { PoButton } from '../po/Controls'
import type { ReactNode } from 'react'

type Props = {
  title: ReactNode
  /** Classe do ícone Font Awesome exibida antes do título. */
  icon?: string
  /** Largura do drawer: usa as classes já existentes (`w-480`, `w-620`, `w-900`…). */
  width?: string
  onClose: () => void
  /**
   * Fechar clicando fora. **Padrão `false`** de propósito: em conteúdo de leitura
   * ou formulário preenchido, fechar sem querer custa o trabalho do usuário. Quem
   * quiser o atalho precisa pedir explicitamente.
   */
  closeOnScrim?: boolean
  footer?: ReactNode
  children: ReactNode
}

/**
 * Modal padrão do Portal — drawer que entra pela direita, altura cheia.
 *
 * Existe para haver UM formato só: as telas repetiam `modal-scrim` + `modal` +
 * `modal-head` na mão, e qualquer variação de marcação virava um popup com cara
 * diferente do resto do sistema.
 */
export function Modal({ title, icon, width = 'w-620', onClose, closeOnScrim = false, footer, children }: Props) {
  return (
    <div className="modal-scrim" onClick={closeOnScrim ? onClose : undefined}>
      <PoDialog className={`modal ${width}`} onDismiss={onClose} onClick={(e) => e.stopPropagation()}>
        <div className="modal-head">
          <h2 className="page-h1">
            {icon && <i className={`fa-solid ${icon}`}></i>} {title}
          </h2>
          <PoButton type="button" className="modal-x" onClick={onClose} aria-label="Fechar">
            <i className="fa-solid fa-xmark"></i>
          </PoButton>
        </div>

        <div className="modal-body u-col u-gap-14">{children}</div>

        {footer && <div className="modal-foot">{footer}</div>}
      </PoDialog>
    </div>
  )
}
