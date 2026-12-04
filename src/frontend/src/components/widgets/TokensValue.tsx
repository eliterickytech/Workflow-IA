import type { TokenDisplay } from '../../lib/tokens'

/** Valor de tokens com a dica (estimado/nao medido/breakdown) e o marcador "parcial". */
export function TokensValue({ value, className }: { value: TokenDisplay; className?: string }) {
  return (
    <span className={className} title={value.title}>
      {value.text}
      {value.partial && <small className="muted u-fs-10 u-ml-6">parcial</small>}
    </span>
  )
}
