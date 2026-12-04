// Placeholders de carregamento (skeleton) — substituem o "Carregando..."
// nos primeiros milissegundos de cada busca/filtro. CSS em utilities.css.

/** Bloco generico (largura e altura configuraveis). */
export function SkeletonBlock({
  w = '100%',
  h = '12px',
  radius = '4px',
  className = '',
}: { w?: string; h?: string; radius?: string; className?: string }) {
  return (
    <span
      className={`skeleton ${className}`}
      style={{ width: w, height: h, borderRadius: radius, display: 'inline-block' }}
    />
  )
}

/** Avatar circular pequeno. */
export function SkeletonAvatar({ size = 32 }: { size?: number }) {
  return (
    <span
      className="skeleton"
      style={{ width: size, height: size, borderRadius: 7, display: 'inline-block', flexShrink: 0 }}
    />
  )
}

interface TableSkeletonProps {
  /** Numero de linhas a renderizar. */
  rows?: number
  /**
   * Schema das colunas. Cada string define a "forma" do conteudo dela:
   *  - 'user'   : avatar + 2 linhas (nome + email muted)
   *  - 'chip'   : 1 pill curto centro-esquerda
   *  - 'text'   : 1 linha de texto
   *  - 'short'  : 1 linha curta
   *  - 'right'  : 1 linha numerica curta a direita
   *  - 'actions': 3 botoezinhos a direita
   */
  cols: Array<'user' | 'chip' | 'text' | 'short' | 'right' | 'actions'>
}

/**
 * Skeleton de tabela `.rt-table` — replica o layout enquanto a 1a chamada
 * ainda nao retornou. Usar para evitar layout shift.
 */
export function TableSkeleton({ rows = 10, cols }: TableSkeletonProps) {
  return (
    <div className="table-wrap">
      <table className="rt-table">
        <tbody>
          {Array.from({ length: rows }).map((_, r) => (
            <tr key={r}>
              {cols.map((kind, c) => (
                <td key={c} className={kind === 'right' ? 'ta-r' : undefined}>
                  {kind === 'user' && (
                    <div className="u-row u-items-center u-gap-10">
                      <SkeletonAvatar />
                      <div className="u-col u-gap-4" style={{ flex: 1, minWidth: 0 }}>
                        <SkeletonBlock w="55%" h="11px" />
                        <SkeletonBlock w="75%" h="9px" />
                      </div>
                    </div>
                  )}
                  {kind === 'chip' && <SkeletonBlock w="70px" h="18px" radius="500px" />}
                  {kind === 'text' && <SkeletonBlock w="70%" h="11px" />}
                  {kind === 'short' && <SkeletonBlock w="50px" h="11px" />}
                  {kind === 'right' && (
                    <span style={{ display: 'inline-block' }}>
                      <SkeletonBlock w="48px" h="11px" />
                    </span>
                  )}
                  {kind === 'actions' && (
                    <div className="row-actions u-justify-end">
                      <SkeletonBlock w="22px" h="22px" radius="4px" />
                      <SkeletonBlock w="22px" h="22px" radius="4px" />
                      <SkeletonBlock w="22px" h="22px" radius="4px" />
                    </div>
                  )}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
