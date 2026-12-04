<!--
  Template COMPARTILHADO do gate HITL de validacao de documentacao.
  Fonte unica: alterar aqui altera o comportamento de TODOS os workflows e agentes.
  Consumido pelas skills de workflow (workflow-basic / workflow-middle / workflow-sdd-simple)
  ao final de cada step, ANTES do handoff para o proximo agente.
  Vars: {{WORKFLOW}} (basic|middle|sdd-simple), {{STEP}} (ordem do step), {{AGENT_ID}},
        {{RESULT_DOC}} (caminho do documento de resultado do agente), {{NEXT_AGENT}}.
-->
# Gate HITL de documentacao — Step {{STEP}} ({{AGENT_ID}})

## 1. Verificar se o gate esta ATIVO (dinamico, por step, na base de dados)

O gate e configuravel POR STEP no workflow da base (`WorkflowStep.requiresApproval`,
editavel no Workflow Builder do portal). O usuario pode ligar/desligar A QUALQUER MOMENTO,
inclusive com a execucao em andamento — por isso consultar SEMPRE, imediatamente antes de
cada gate (NUNCA reaproveitar a leitura de um step anterior):

```
"${CLAUDE_PROJECT_DIR}/.ai/hooks/bin/ma-hooks.dll" workflow_gates --workflow {{WORKFLOW}}
```

A saida lista cada step com o flag `requiresApproval`. Localizar o step {{STEP}}:

- `requiresApproval=false` -> gate DESLIGADO: registrar no chat "Gate {{STEP}} pulado
  (requiresApproval=false no workflow {{WORKFLOW}})", gerar o handoff e invocar {{NEXT_AGENT}} direto.
- `requiresApproval=true` -> gate LIGADO: seguir o passo 2.
- tool falhou / API fora -> FAIL-SAFE: tratar como LIGADO e avisar o usuario que o flag nao
  pode ser consultado (`ma-hooks auth_login` resolve na maioria dos casos).

## 2. Apresentar o resultado do agente

Mostrar ao usuario o documento de resultado do step — gerado OBRIGATORIAMENTE a partir do
template correspondente em [`.ai/_shared/templates/agents/result/`](../agents/result/):

- Documento: `{{RESULT_DOC}}`
- Resumo no chat: 3-5 linhas com as decisoes principais do agente.

## 3. Perguntar via AskUserQuestion

- header: "Gate {{STEP}} - {{AGENT_ID}}"
- question: "A documentacao produzida pelo {{AGENT_ID}} esta adequada? (`{{RESULT_DOC}}`)"
- options: ["Continuar", "Ajustar", "Cancelar"]

## 4. Tratamento das respostas

- **Continuar** -> registrar a aprovacao no tracking (conforme a skill do workflow), gerar o
  handoff do step e invocar {{NEXT_AGENT}}.
- **Ajustar** -> coletar o feedback do usuario e re-invocar o MESMO agente com o feedback;
  NAO regenerar handoff (a re-invocacao nao muda o contrato com o proximo step); incrementar
  o contador de ajustes do step. Ao 3o `Ajustar` consecutivo no mesmo step, perguntar se o
  usuario deseja cancelar o workflow.
- **Cancelar** -> gerar handoff parcial marcado `STATUS: CANCELADO em Step {{STEP}}`,
  registrar o ponto de parada no tracking e encerrar a execucao.
