<!--
  FORMATO DO ARTEFATO - "Relatorio Executivo" - agente Product Owner Final.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Todo numero/metrica vem dos artefatos reais da atividade; nada estimado como se fosse medido.
  - Criterio sem evidencia = NAO atendido. A decisao final sempre tem justificativa.
-->

# Relatorio Executivo - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Subprojetos impactados | {subprojetos} |
| Decisao final | {APROVADO / REPROVADO} |

## Resumo Executivo

{1 paragrafo: objetivo da entrega, o que foi entregue e o desfecho}

## Validacao do Gate Tecnico

- **Parecer do passo de validacao:** {APROVADO/REPROVADO + referencia ao artefato}

## Criterios de Aceite

| Criterio | Status | Evidencia |
|----------|--------|-----------|
| {C1 - nome} | {Atendido / Nao atendido} | {teste/log/screenshot que comprova} |

## Definition of Done

- [ ] {item da DoD} - {atendido? evidencia}

## Artefatos da Atividade Revisados

| Artefato | Agente | Situacao |
|----------|--------|----------|
| {nome} | {agente} | {completo / com lacuna: qual} |

## Metricas da Entrega

| Metrica | Valor |
|---------|-------|
| {criterios validados} | {n/n} |
| {testes executados} | {resultado} |
| {cobertura} | {percentual ou "(a definir)"} |

## Riscos, Pendencias e Recomendacoes

- {risco/pendencia + responsavel sugerido + proximo passo}

## Justificativa da Decisao

{paragrafo: por que APROVADO ou REPROVADO, com base nas secoes acima}
