<!--
  FORMATO DO ARTEFATO - "Relatorio de Implementacao Frontend" - agente Frontend Specialist.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Toda evidencia (lint, build, teste, cobertura) e REAL: comando executado + resultado observado.
  - Arquivos listados devem bater com o diff do workspace; nada de arquivo omitido.
  - O que nao foi concluido entra em "Pendencias" COM proposta - nunca declarado como feito.
-->

# Relatorio de Implementacao Frontend - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Subprojeto | {subprojeto de UI} |
| Branch de trabalho | {branch do workspace} |

## Resumo da Implementacao

{1 paragrafo: o que foi implementado e como atende aos criterios da atividade}

## Mudancas por Arquivo

| Arquivo | Acao | O que mudou |
|---------|------|-------------|
| {caminho real} | {criado/alterado/removido} | {resumo objetivo} |

## Internacionalizacao (i18n)

| Chave | pt | en | es |
|-------|----|----|----|
| {chave} | {texto} | {texto} | {texto} |

## Testes

| Spec | Cenario coberto |
|------|-----------------|
| {arquivo.spec.ts} | {sucesso/falha/borda} |

## Evidencias de Qualidade

- **Lint:** {comando} -> {resultado}
- **Build:** {comando} -> {resultado}
- **Testes:** {comando} -> {resultado: total/passaram/falharam}
- **Cobertura:** {percentual na area alterada; baseline anterior -> atual}

## Evidencias Visuais

- {screenshot/descricao do estado da tela; "(nao capturado)" + motivo quando nao for possivel}

## Pendencias e Pontos de Atencao para os Proximos Agentes

- {pendencia + proposta; pontos que review/testes devem olhar com atencao}

Quando houver bloqueio, descreva o motivo e a evidencia em Pendencias. Nos campos estruturados, use o estado de bloqueio permitido pelo contrato e listas vazias para entregas inexistentes. Nunca invente PR, teste executado ou aprovacao para preencher o formato.
