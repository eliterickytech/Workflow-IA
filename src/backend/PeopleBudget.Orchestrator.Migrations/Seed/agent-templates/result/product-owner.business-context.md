<!--
  FORMATO DO ARTEFATO - "Contexto de Negocio" - agente Product Owner.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Preencher os {...} com dados REAIS (issue do {tracker} + codigo + RAG). NUNCA inventar.
  - O que nao for confirmavel: "(a definir)" e entra na secao "Perguntas em Aberto" COM proposta.
  - Ordem fixa das secoes; nao remover. Sem detalhe tecnico de implementacao.
-->

# Contexto de Negocio - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Sprint | {sprint ou "N/A"} |
| Tipo | {tipo} |
| Prioridade | {prioridade} |
| Reporter | {reporter} |
| Cliente referencia | {cliente ou "(a definir)"} |
| Componentes | {componentes} |
| Modulo(s) impactado(s) | {modulos} |

## Objetivo do Negocio

{1 paragrafo: o resultado de negocio que a issue garante - mensuravel quando possivel}

### Problema a Resolver
{descricao do problema atual, com evidencia}

### Consequencias observadas
{bullets: impactos hoje - suporte, retrabalho, risco operacional}

### Beneficio Esperado
{bullets: ganhos de negocio ao resolver}

## Stakeholders Impactados

| Stakeholder | Interesse |
|-------------|-----------|
| {quem} | {o que quer / por que se importa} |

## Entidades de Negocio

{por entidade: definicao + estado atual x desejado}

## Fluxos de Negocio

{fluxo atual x desejado, passo a passo; tabela de candidatos se houver ambiguidade de escopo}

## Restricoes e Consideracoes

{bullets: i18n, contrato de API, regra de negocio, acessibilidade, compliance}

## Referencias de Codigo (evidencias)

{bullets: caminhos reais consultados (arquivo:linha)}

## Perguntas em Aberto e Pendencias de Entendimento

{cada item: o que ficou sem confirmar + proposta/solucao plausivel + o que falta para fechar}
