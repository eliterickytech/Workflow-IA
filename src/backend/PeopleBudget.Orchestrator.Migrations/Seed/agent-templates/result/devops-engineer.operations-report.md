<!--
  FORMATO DO ARTEFATO - "Relatorio de Operacoes" - agente DevOps Engineer.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Diagnostico ancorado em dado real consultado (pipeline, branch, PR); nada suposto.
  - Cada melhoria com os 5 campos completos; priorizacao por impacto x esforco.
-->

# Relatorio de Operacoes - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Subprojetos analisados | {subprojetos} |

## Diagnostico Rapido

{1 paragrafo: estado atual de pipeline, governanca e riscos principais, com base no que foi consultado}

## Melhorias Recomendadas (priorizadas)

### 1. {titulo curto} - prioridade {alta/media/baixa}
- **Problema atual:** {o que esta errado/fragil hoje}
- **Recomendacao:** {o que implementar}
- **Motivo tecnico:** {por que isso resolve}
- **Exemplo pratico:** {contexto -> acao -> resultado esperado}
- **Risco se nao aplicar:** {impacto de manter como esta}

## Verificacao da Expedicao

| Item | Situacao |
|------|----------|
| Base da branch da atividade conforme tipo da ISSUE e politica injetada do projeto | {conforme/desvio/nao aplicavel/nao verificado, com politica e evidencia} |
| Destino do PR e propagacao dos commits conforme politica injetada do projeto | {conforme/desvio/nao aplicavel/nao verificado, com politica e evidencia} |
| Base da branch de expedicao conforme politica injetada do projeto | {conforme/desvio/nao aplicavel/nao verificado, com politica e evidencia} |
| Promocao de commits aprovados conforme politica injetada do projeto | {conforme/desvio/nao aplicavel/nao verificado, com politica e evidencia} |

## Riscos e Mitigacoes

- {risco + mitigacao}

## Metricas de Sucesso

- {DORA e afins: lead time, taxa de falha de deploy, MTTR, custo - baseline e alvo}

## Checklist Operacional

- [ ] {item verificavel}

## Proximos Passos

- {acao + responsavel sugerido}

Quando houver bloqueio, descreva o motivo e a evidencia em Pendencias. Nos campos estruturados, use o estado de bloqueio permitido pelo contrato e listas vazias para entregas inexistentes. Nunca invente PR, teste executado ou aprovacao para preencher o formato.
