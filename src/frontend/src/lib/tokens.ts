/**
 * Exibicao de tokens que distingue "medido", "estimado" e "nao medido".
 *
 * Nem toda CLI expoe consumo: nessas etapas o backend grava tokensUsed = 0 com
 * `tokensNotMeasured: true`, e o zero significa DESCONHECIDO. Outras etapas tem tokens
 * estimados pelo tamanho do texto (`tokensEstimated: true`). Estas funcoes nunca mostram
 * "0" para o que nao foi medido e marcam o estimado com "~".
 */

export interface StepTokensLike {
  tokensUsed: number
  tokensEstimated?: boolean | null
  tokensNotMeasured?: boolean | null
  usageSource?: string | null
  inputTokens?: number | null
  outputTokens?: number | null
  cacheReadTokens?: number | null
  cacheWriteTokens?: number | null
}

/** Resultado pronto para a tela: texto, marcador "parcial" e dica do atributo title. */
export interface TokenDisplay {
  text: string
  /** Ha etapas nao medidas somadas como zero: o total e um piso. */
  partial: boolean
  title?: string
}

export const NOT_MEASURED_LABEL = 'não medido'

const exact = (v: number) => v.toLocaleString('pt-BR')

/** Formato compacto ja usado nas telas de execucao: 950, 12k, 1.25M. */
export function fmtTokenCount(v: number): string {
  if (v >= 1_000_000) return (v / 1_000_000).toFixed(2) + 'M'
  if (v >= 1_000) return (v / 1_000).toFixed(0) + 'k'
  return String(v)
}

const plural = (n: number, word: string) => `${n} ${word}${n > 1 ? 's' : ''}`

/** Base de todos os formatos: um total e quantas etapas foram estimadas ou nao medidas. */
export function describeTokens(
  total: number,
  estimatedSteps = 0,
  notMeasuredSteps = 0,
  format: (v: number) => string = fmtTokenCount,
): TokenDisplay {
  if (notMeasuredSteps > 0 && total === 0) {
    return {
      text: NOT_MEASURED_LABEL,
      partial: false,
      title: `${plural(notMeasuredSteps, 'etapa')} sem consumo exposto pela CLI: tokens desconhecidos.`,
    }
  }
  const lines = [`${exact(total)} tokens`]
  if (estimatedSteps > 0) lines.push(`Estimado: ${plural(estimatedSteps, 'etapa')} com tokens estimados pelo tamanho do texto.`)
  if (notMeasuredSteps > 0) lines.push(`Parcial: ${plural(notMeasuredSteps, 'etapa')} sem consumo exposto pela CLI (fora da soma).`)
  return {
    text: (estimatedSteps > 0 ? '~' : '') + format(total),
    partial: notMeasuredSteps > 0,
    title: lines.join('\n'),
  }
}

function breakdownLines(step: StepTokensLike): string[] {
  const parts: [string, number | null | undefined][] = [
    ['Entrada', step.inputTokens],
    ['Saída', step.outputTokens],
    ['Cache leitura', step.cacheReadTokens],
    ['Cache escrita', step.cacheWriteTokens],
  ]
  return parts.filter(([, v]) => v != null).map(([k, v]) => `${k}: ${exact(v as number)}`)
}

/** Tokens de uma etapa. `format` permite o numero exato (modal) ou o compacto (timeline). */
export function stepTokens(step: StepTokensLike, format: (v: number) => string = fmtTokenCount): TokenDisplay {
  const source = step.usageSource ? `Fonte: ${step.usageSource}` : null
  if (step.tokensNotMeasured) {
    return {
      text: NOT_MEASURED_LABEL,
      partial: false,
      title: ['A CLI desta etapa não expõe consumo: tokens desconhecidos.', source].filter(Boolean).join('\n'),
    }
  }
  const lines = [`${exact(step.tokensUsed)} tokens`]
  if (step.tokensEstimated) lines.push('Estimado pelo tamanho do texto, não medido.')
  lines.push(...breakdownLines(step))
  if (source) lines.push(source)
  return {
    text: (step.tokensEstimated ? '~' : '') + format(step.tokensUsed),
    partial: false,
    title: lines.join('\n'),
  }
}

/** Total de um conjunto de etapas (execucao ou macro-etapa). */
export function totalTokens(total: number, steps: readonly StepTokensLike[]): TokenDisplay {
  const estimated = steps.filter((s) => s.tokensEstimated && !s.tokensNotMeasured).length
  const notMeasured = steps.filter((s) => s.tokensNotMeasured).length
  return describeTokens(total, estimated, notMeasured)
}

export interface ActivityTokensLike {
  totalTokens?: number | null
  executionCount?: number | null
  tokensNotMeasuredSteps?: number | null
  tokensEstimatedSteps?: number | null
}

/** Consumo somado de uma atividade. Sem execucao (ou API antiga sem o campo) = "—". */
export function activityTokens(a: ActivityTokensLike): TokenDisplay {
  if (!a.executionCount) return { text: '—', partial: false, title: 'Sem execução' }
  return describeTokens(a.totalTokens ?? 0, a.tokensEstimatedSteps ?? 0, a.tokensNotMeasuredSteps ?? 0)
}
