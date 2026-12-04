<!--
  FORMATO DO ARTEFATO - "ADR (Architecture Decision Record)" - agente Systems Architect.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Um documento por decisao relevante. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Uma decisao por ADR; numerar sequencialmente dentro da atividade.
  - Alternativas consideradas sao obrigatorias - decisao sem alternativa e defeito de entrega.
-->

# ADR-{nn}: {titulo curto da decisao}

**Status:** {Proposed | Accepted | Superseded}
**Issue:** {chave-da-issue}

## Contexto

- {problema e restricoes que motivam a decisao}
- {alternativas consideradas, com pros e contras}

## Decisao

- {escolha tecnica e justificativa}

## Consequencias

- {beneficios, trade-offs, impactos em outros subprojetos/times}

## Follow-up

- {tarefas decorrentes, responsaveis, revisao futura}
