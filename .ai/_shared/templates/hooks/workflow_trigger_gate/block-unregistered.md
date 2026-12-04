<!--
  Template de mensagem do hook 'workflow_trigger_gate' (chave: block-unregistered).
  BLOQUEIO de PreToolUse: acao que muda alguma coisa sem atividade assumida na sessao do harness.
  Vale nas 4 CLIs (Claude, Codex, Gemini, Copilot), no terminal e dentro do VS Code.
  Variaveis: {{ACTION}} (o que foi tentado), {{CATALOG}} (nao usada)
  A familia 'templates' e DbToFile: edite no Portal (Modelos de Prompt), nao so neste arquivo.
  Este comentario e removido antes do uso.
-->
[workflow_trigger_gate] {{ACTION}} sem atividade assumida nesta sessao - BLOQUEADO.
Sem atividade, o trabalho nao existe para o Portal: nao entra na contagem, nao tem tempo medido
nem token contabilizado.

Pergunte ao usuario a ISSUE e assuma a atividade antes de voltar a esta acao:
  dotnet .ai/hooks/bin/ma-hooks.dll track_activity start-harness --issue <ISSUE>
Ela cadastra a atividade no projeto ativo com o workflow Harness (ou passa a existente para ele) e
abre a execucao conduzida por esta sessao. Nao ha workflow para escolher.

Se o usuario nao quer trabalhar numa ISSUE, a sessao e sem harness: ele responde "Nao" na primeira
pergunta da sessao, e nenhum hook roda.
