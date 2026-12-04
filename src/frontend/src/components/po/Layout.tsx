import type { CSSProperties, HTMLAttributes } from 'react'

/** Grade fluida: reduz as colunas conforme a largura disponivel do container. */
export function PoGrid({
  minColumnWidth = 240,
  gap = 'medium',
  className = '',
  style,
  ...props
}: HTMLAttributes<HTMLDivElement> & {
  minColumnWidth?: number
  gap?: 'small' | 'medium' | 'large'
}) {
  return (
    <div
      {...props}
      className={`pbo-grid pbo-gap-${gap} ${className}`}
      style={{ '--pbo-grid-min': `${minColumnWidth}px`, ...style } as CSSProperties}
    />
  )
}

/** Mesma grade para indicadores simples e indicadores com graficos. */
export function PoKpiGrid(props: HTMLAttributes<HTMLDivElement>) {
  return (
    <PoGrid minColumnWidth={200} {...props} className={`pbo-kpi-grid ${props.className ?? ''}`} />
  )
}
