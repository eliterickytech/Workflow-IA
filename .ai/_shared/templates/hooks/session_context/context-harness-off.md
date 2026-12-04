<!--
  Template de mensagem do hook 'session_context' (chave: context-harness-off).
  Aviso de sessao com o harness desligado, injetado em todo SessionStart dela (inicio,
  retomada e compactacao), para o modelo nao seguir os passos do orquestrador nem perguntar de novo.
  Variaveis: {{SESSION}}
  A familia 'templates' e DbToFile: edite no Portal (Modelos de Prompt), nao so neste arquivo.
  Este comentario e removido antes do uso.
-->
HARNESS DESLIGADO NESTA SESSAO (resposta "Nao" a "Deseja utilizar o harness?"):
  A sessao nao usa nada do harness: nenhum hook roda, a API do orquestrador nao e chamada e as
  tools MCP do harness nao se aplicam. Nao peca ISSUE, nao registre atividade e nao rode
  comandos do ma-hooks. A secao 0 do AGENTS.md (passos 1 a 3) nao se aplica a esta sessao.
  Para ligar: dotnet .ai/hooks/bin/ma-hooks.dll harness on --session {{SESSION}}
