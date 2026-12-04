<!--
  FORMATO DO ARTEFATO - "Relatorio de Automacao" - agente Test Automation Specialist.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Toda execucao e REAL: suite executada + resultado observado; nunca inventar resultado.
  - Cada teste criado/alterado mapeado ao criterio de aceite que cobre.
-->

# Relatorio de Automacao - {chave-da-issue}

## Identificacao

| Campo | Valor |
|-------|-------|
| Issue | {chave} - {titulo} |
| Repositorio de automacao | {subprojeto} |

## Cobertura por Criterio

| Criterio | Teste (arquivo/cenario) | Tipo | Status |
|----------|-------------------------|------|--------|
| {C1} | {caminho do teste} | {UI/API} | {novo/ajustado/reutilizado} |

## Artefatos de Automacao Criados/Alterados

| Arquivo | Acao | O que mudou |
|---------|------|-------------|
| {page/elements/fixture/teste} | {criado/alterado} | {resumo} |

## Execucao da Suite

- **Comando:** {comando executado}
- **Resultado:** {n passaram / n falharam / flaky estabilizados}
- **Evidencias:** {screenshots/videos identificados por criterio}

## Defeitos de Produto Encontrados

| # | Defeito | Cenario | Evidencia | Responsavel sugerido |
|---|---------|---------|-----------|----------------------|
| 1 | {o que falhou no produto} | {cenario} | {evidencia} | {agente} |

## Pendencias e Pontos de Atencao

- {pendencia + proposta}
