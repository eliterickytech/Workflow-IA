<!--
  FORMATO DO ARTEFATO - "Criterios de Aceite" - agente Product Owner.
  Par de saida do prompt _shared/templates/agents/prompt/_skeleton.instructions.md (#saida). Injetavel
  como OUTPUT FORMAT no runtime. Neutro entre LLMs.

  REGRAS DE PREENCHIMENTO:
  - Um criterio por bloco C{n}, no formato Dado/Quando/Entao.
  - Cobrir caminho feliz E casos de erro/borda/observabilidade.
  - Criterios testaveis e rastreaveis; Status inicia "Pendente"; nao inventar evidencia.
-->

# Criterios de Aceite - {chave-da-issue}

## C1: {nome curto do criterio}
- **Dado** {contexto inicial}
- **Quando** {acao realizada}
- **Entao** {resultado esperado}
- **E** {efeitos adicionais / observabilidade, se houver}
- **Status:** Pendente
- **Evidencias:** -

## C2: {nome curto do criterio}
{...mesmo formato; repetir um bloco por criterio, cobrindo sucesso e casos de erro/borda}
