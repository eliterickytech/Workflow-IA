<!--
  FORMATO DO ARTEFATO - "Requisitos + Cenarios BDD" - agente Requirements Analyst.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Preencher os {...} com dados REAIS (artefatos do PO + codigo + RAG). NUNCA inventar.
  - Cada criterio de aceite gera ao menos um requisito e um cenario BDD vinculado.
  - O que nao for confirmavel: "(a definir)" e entra em "Perguntas em Aberto" COM proposta.
-->

# Requisitos e Cenarios BDD - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Subprojetos impactados | {subprojetos injetados em PROJECTS} |

## Glossario

| Termo | Definicao |
|-------|-----------|
| {termo} | {definicao unica usada em todos os artefatos} |

## Requisitos Funcionais

### RF-{nnn}: {nome curto}
- **Descricao:** como {perfil}, quero {capacidade}, para {beneficio}
- **Origem:** {criterio de aceite / secao do contexto de negocio}
- **Subprojeto(s):** {quais e o que muda em cada um}
- **Interfaces:** {endpoint / mensagem / tela afetada, quando aplicavel}

## Requisitos Nao Funcionais

### NFR-{nnn}: {nome curto}
- **Categoria:** {seguranca-LGPD | observabilidade | performance | resiliencia | operabilidade}
- **Descricao:** {limite mensuravel}
- **Origem:** {criterio / regra}

## Cenarios BDD

{um bloco Gherkin por cenario; tag do criterio coberto no cabecalho}

```gherkin
@{criterio}
Cenario: {nome}
  Dado {contexto inicial}
  Quando {acao realizada}
  Entao {resultado esperado}
  E {observabilidade / efeito adicional, se houver}
```

## Matriz de Rastreabilidade

| Criterio | Requisito(s) | Cenario(s) | Fonte |
|----------|--------------|------------|-------|
| {C1} | {RF-001} | {@C1 - nome} | {issue / secao} |

## Dependencias e Riscos para o Proximo Passo

- {dependencia ou risco + impacto + proposta}

## Perguntas em Aberto e Pendencias de Entendimento

- {o que ficou sem confirmar + proposta plausivel + o que falta para fechar}
