<!--
  FORMATO DO ARTEFATO - "Checklist Final de Pendencias" - agente Product Owner Final.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Produzido
  APENAS quando ha pendencia ou reprovacao. Injetavel como OUTPUT FORMAT no runtime.

  REGRAS DE PREENCHIMENTO:
  - Cada pendencia e rastreavel: origem (criterio/artefato), responsavel sugerido e criterio de fechamento.
-->

# Checklist Final - {chave-da-issue}

## Situacao

{1 frase: por que este checklist existe (reprovacao ou pendencias na aprovacao)}

## Definition of Done

- [{x ou espaco}] {item da DoD} {- lacuna encontrada, quando nao atendido}

## Pendencias

| # | Pendencia | Origem | Responsavel sugerido | Fecha quando |
|---|-----------|--------|----------------------|--------------|
| 1 | {o que falta} | {criterio/artefato} | {agente/papel} | {condicao objetiva de fechamento} |

## Recomendacoes para o Proximo Ciclo

- {recomendacao acionavel}
