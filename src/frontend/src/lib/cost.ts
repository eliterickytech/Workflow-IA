/**
 * Exibicao de custo que distingue "custo zero" de "custo desconhecido" (RIC-271).
 *
 * A execucao roda por CLI em flat-rate, e nem toda CLI informa dolar: o gemini mede tokens
 * mas nao custo. Ate a RIC-271 o backend preenchia esse buraco com uma tabela de precos de
 * gpt-4o, e o painel somava o numero inventado ao real sem aviso. Agora o custo nao
 * reportado chega como zero com `costReported: false`, e estas funcoes mostram isso em vez
 * de "$0.0000".
 */

export interface CostLike {
  costUsd: number
  /** false = a CLI nao informou; null/ausente = registro antigo, origem desconhecida. */
  costReported?: boolean | null
}

const usd = (value: number) => '$' + value.toFixed(4)

/** Texto do custo de uma etapa. */
export function stepCostLabel(step: CostLike): string {
  return step.costReported === false ? 'n/r' : usd(step.costUsd)
}

/** Dica do custo de uma etapa, para o atributo title. */
export function stepCostTitle(step: CostLike): string | undefined {
  return step.costReported === false
    ? 'Custo nao reportado pela CLI. O consumo real esta nos tokens.'
    : undefined
}

/** Quantas etapas ficaram sem custo informado. */
export function unreportedCount(steps: readonly CostLike[]): number {
  return steps.filter((step) => step.costReported === false).length
}

/**
 * Texto de um total. Com alguma etapa sem custo informado, o total e um piso: ganha um "+"
 * e a dica diz quantas etapas ficaram de fora.
 */
export function totalCostLabel(total: number, steps: readonly CostLike[]): string {
  return unreportedCount(steps) > 0 ? usd(total) + '+' : usd(total)
}

/** Dica de um total, para o atributo title. */
export function totalCostTitle(steps: readonly CostLike[]): string | undefined {
  const missing = unreportedCount(steps)
  if (missing === 0) return undefined
  return `${missing} etapa${missing > 1 ? 's' : ''} sem custo reportado pela CLI: o total e um piso. O teto que protege a cota e o de tokens.`
}

/**
 * Custo ja somado pelo backend (ex.: atividade), sem as etapas na mao. `costReported: false`
 * = pelo menos uma etapa ficou sem custo: o total e um piso e ganha o mesmo "+".
 */
export function aggregateCostLabel(total: number, costReported?: boolean | null): string {
  return costReported === false ? usd(total) + '+' : usd(total)
}

/** Dica do custo somado, para o atributo title. */
export function aggregateCostTitle(costReported?: boolean | null): string | undefined {
  return costReported === false
    ? 'Custo parcial: alguma etapa ficou sem custo reportado pela CLI, o total e um piso.'
    : undefined
}
