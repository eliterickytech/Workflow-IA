<!--
  FORMATO DO ARTEFATO - "Parecer de Validacao" - agente Testing Validator.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Auditoria baseada em conferencia real: item declarado x evidencia verificada.
  - Decisao final justificada; pendencia sempre com responsavel e criterio de fechamento.
-->

# Parecer de Validacao - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Parecer | {APROVADO / NECESSITA AJUSTES / REPROVADO} |

## Pre-condicoes

| Gate | Situacao |
|------|----------|
| Parecer de revisao do passo anterior aprovado | {sim/nao/N-A + referencia} |
| Relatorio de QA presente | {sim/nao} |
| Correcoes fechadas | {sim/nao/N-A} |

## Auditoria de Rastreabilidade

| Criterio | Cenario executado | Evidencia verificada | Veredicto |
|----------|-------------------|----------------------|-----------|
| {C1} | {sim/nao} | {integra / invalida: motivo} | {conforme / lacuna} |

## Conferencia de Numeros

- {resultado de suite / cobertura declarados x conferidos; divergencias apontadas}

## Defeitos e Pendencias Auditados

| # | Item | Situacao | Responsavel | Fecha quando |
|---|------|----------|-------------|--------------|
| 1 | {defeito/pendencia} | {fechado/aberto} | {agente} | {condicao} |

## Justificativa do Parecer

{paragrafo: decisao ancorada na auditoria acima}

## Orientacoes para o Gate de Negocio

- {o que o gate de negocio deve conferir com atencao}
