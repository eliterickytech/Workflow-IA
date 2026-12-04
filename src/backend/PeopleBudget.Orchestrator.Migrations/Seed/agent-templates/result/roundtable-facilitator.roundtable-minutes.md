<!--
  FORMATO DO ARTEFATO - "Ata da Mesa Redonda" - agente Roundtable Facilitator.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Toda decisao tem consenso, responsavel e criterio de fechamento; sem isso vira pendencia.
  - Registrar o que NAO deve ser tocado por subprojeto - e tao importante quanto o que muda.
-->

# Ata da Mesa Redonda - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Subprojetos em pauta | {subprojetos injetados em PROJECTS} |
| Artefatos revisados | {lista dos artefatos de entrada citados} |

## Participantes (papeis)

| Papel | Presenca |
|-------|----------|
| {papel} | {presente / ausencia justificada: motivo} |

## Decisoes

| # | Decisao | Consenso | Responsavel | Criterio de fechamento |
|---|---------|----------|-------------|------------------------|
| 1 | {o que foi decidido} | {unanime / maioria: placar} | {papel} | {condicao objetiva} |

## Escopo por Subprojeto

### {subprojeto}
- **Sera alterado:** {arquivos/classes/fluxos reais}
- **NAO tocar:** {o que fica fora do escopo}
- **Evidencias esperadas:** {teste, log, screenshot}

## Riscos

| Risco | Classificacao | Mitigacao |
|-------|---------------|-----------|
| {risco} | {alto/medio/baixo} | {acao} |

## Plano Consensual

- {ordem de implementacao com dependencias}

## Pendencias para o Proximo Agente

- {pendencia + o que falta para fechar}
