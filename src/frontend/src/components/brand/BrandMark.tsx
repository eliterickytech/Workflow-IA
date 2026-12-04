// Marca "Convergência" — fonte única de verdade do logo (mock brand/mao-mark.svg):
// retângulo arredondado com gradiente TOTVS e três frentes (PO · Architect · Dev)
// convergindo num único nó de entrega. Recebe um gradId próprio porque pode ser
// renderizada mais de uma vez na mesma página (ids de gradiente precisam ser únicos).

export function BrandMark({
  size = 30,
  gradId = 'brand-mark',
  title = 'Multi Agentes Orchestrator',
}: {
  size?: number
  gradId?: string
  title?: string
}) {
  return (
    <svg width={size} height={size} viewBox="0 0 64 64" role="img" aria-label={title}>
      <defs>
        <linearGradient id={gradId} x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stopColor="#12b8da" />
          <stop offset="1" stopColor="#0c6fbe" />
        </linearGradient>
      </defs>
      <rect x="2" y="2" width="60" height="60" rx="15" fill={`url(#${gradId})`} />
      <g stroke="#fff" strokeWidth="2.6" fill="none" strokeLinecap="round">
        <path d="M16 17 C30 17 33 32 47 32" opacity=".92" />
        <path d="M16 32 H47" opacity=".92" />
        <path d="M16 47 C30 47 33 32 47 32" opacity=".92" />
      </g>
      <g fill="#fff">
        <circle cx="16" cy="17" r="3.8" />
        <circle cx="16" cy="32" r="3.8" />
        <circle cx="16" cy="47" r="3.8" />
        <circle cx="48" cy="32" r="6.6" />
      </g>
    </svg>
  )
}
