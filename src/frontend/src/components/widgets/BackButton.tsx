import { PoButton } from '../po/Controls'
import { useNavigate } from 'react-router-dom'

interface Props {
  /** Caminho explicito; quando ausente usa history back (navigate(-1)). */
  to?: string
  /** Texto do botao. Default: "Voltar". */
  label?: string
}

/**
 * Botao "Voltar" padrao das telas. Mesmo estilo dos demais botoes de acao
 * do cabecalho (`btn-mini ghost`) com icone + label sempre visiveis. Para
 * posicionar a direita do titulo, embrulhar num container com `u-ml-auto`.
 */
export function BackButton({ to, label = 'Voltar' }: Props) {
  const navigate = useNavigate()
  const onClick = () => {
    if (to) navigate(to)
    else navigate(-1)
  }
  return (
    <PoButton
      type="button"
      className="btn-mini ghost"
      onClick={onClick}
      title={label}
      aria-label={label}
    >
      <i className="fa-solid fa-arrow-left"></i>
      <span className="u-ml-4">{label}</span>
    </PoButton>
  )
}
