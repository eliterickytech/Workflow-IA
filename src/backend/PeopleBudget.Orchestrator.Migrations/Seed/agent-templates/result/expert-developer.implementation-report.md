<!--
  FORMATO DO ARTEFATO - "Relatorio de Implementacao" - agente Expert Developer.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Toda evidencia (build, teste, cobertura) e REAL: comando executado + resultado observado.
  - Arquivos listados devem bater com o diff do workspace; nada de arquivo omitido.
  - O que nao foi concluido entra em "Pendencias" COM proposta - nunca declarado como feito.
-->

# Relatorio de Implementacao - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Subprojetos alterados | {subprojetos} |
| Branch de trabalho | {branch do workspace} |

## Resumo da Implementacao

{1 paragrafo: o que foi implementado e como atende aos criterios da atividade}

## Mudancas por Arquivo

| Arquivo | Acao | O que mudou |
|---------|------|-------------|
| {caminho real} | {criado/alterado/removido} | {resumo objetivo} |

## Decisoes Tecnicas Durante a Implementacao

- {decisao tomada + motivo; divergencia do refinamento (se houver) sinalizada e justificada}

## Testes

| Teste | Tipo | Cenario coberto |
|-------|------|-----------------|
| {nome} | {unit/integration} | {sucesso/falha/borda} |

## Evidencias de Qualidade

- **Build:** {comando} -> {resultado}
- **Testes:** {comando} -> {resultado: total/passaram/falharam}
- **Cobertura (quando aplicavel):** {baseline anterior -> atual na area alterada}

## Pendencias e Pontos de Atencao para os Proximos Agentes

- {pendencia + proposta; pontos que os proximos passos (revisao, testes) devem olhar com atencao}

Quando houver bloqueio, descreva o motivo e a evidencia em Pendencias. Nos campos estruturados, use o estado de bloqueio permitido pelo contrato e listas vazias para entregas inexistentes. Nunca invente PR, teste executado ou aprovacao para preencher o formato.
