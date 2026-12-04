<!--
  FORMATO DO ARTEFATO - "Relatorio de QA" - agente Testing Specialist.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Toda execucao e REAL: comando/suite executada + resultado observado; nunca inventar resultado.
  - Cada criterio tem cenario executado E evidencia identificada; lacuna vira gap explicito.
-->

# Relatorio de QA - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Subprojetos validados | {subprojetos} |
| Gate de entrada | {parecer de revisao do passo anterior APROVADO? correcoes fechadas?} |

## Matriz de Rastreabilidade

| Criterio | Cenario BDD | Execucao | Resultado | Evidencia |
|----------|-------------|----------|-----------|-----------|
| {C1} | {@C1 - nome} | {suite/spec executada} | {PASSOU/FALHOU} | {arquivo de evidencia} |

## Execucao das Suites

| Subprojeto | Suite | Resultado | Cobertura |
|------------|-------|-----------|-----------|
| {subprojeto} | {unit/integration/E2E} | {n passaram / n falharam} | {% na area impactada} |

## Defeitos Encontrados

| # | Defeito | Cenario | Evidencia | Responsavel sugerido |
|---|---------|---------|-----------|----------------------|
| 1 | {o que falhou} | {cenario} | {evidencia} | {agente} |

## Analise de Conformidade

- {gaps de cobertura, cenarios de borda nao exercitados, riscos residuais}

## Pendencias para o Proximo Passo

- {o que o auditor deve conferir com atencao}
