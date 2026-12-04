<!--
  Template de mensagem do hook 'session_context' (chave: context-harness).
  Pergunta do harness no inicio da sessao, com o id da sessao nos dois comandos.
  Variaveis: {{SESSION}}
  A familia 'templates' e DbToFile: edite no Portal (Modelos de Prompt), nao so neste arquivo.
  Este comentario e removido antes do uso.
-->
PRIMEIRA PERGUNTA DA SESSAO (AGENTS.md secao 0, passo 0), antes de ISSUE ou qualquer acao:
  "Deseja utilizar o harness?"   [ ] Sim   [ ] Nao
Use a ferramenta de pergunta da sua CLI se houver; senao, pergunte em texto e espere a resposta.
  - Sim: dois comandos, nesta ordem.
    1. src/scripts-utils/start-workflow-ai/bin/publish/start-workflow-ai.exe
       Se o arquivo nao existir, publique antes:
       dotnet publish src/scripts-utils/start-workflow-ai -c Release -o src/scripts-utils/start-workflow-ai/bin/publish
       Derruba o que estiver de pe, republica o ma-hooks (hooks e ponte MCP) e sobe API, RAG,
       Portal e Worker do codigo atual. Leva alguns minutos: rode com tempo limite de 10 minutos.
    2. dotnet .ai/hooks/bin/ma-hooks.dll harness on --session {{SESSION}}
       Grava a resposta e imprime o contexto da sessao, lido da API que acabou de subir.
    Depois pergunte a ISSUE: a atividade e conduzida nesta sessao com o workflow Harness, sem
    escolher workflow (o MAF com workflow do catalogo fica no Portal).
    PRIORIDADE ZERO: recebida a ISSUE, a PRIMEIRA acao e registra-la no Portal, antes de ler,
    analisar ou responder qualquer coisa:
      dotnet .ai/hooks/bin/ma-hooks.dll track_activity start-harness --issue <ISSUE>
    So siga com a saida [OK]; com [ERRO], mostre a saida e pare.
  - Nao: dotnet .ai/hooks/bin/ma-hooks.dll harness off --session {{SESSION}}
    A sessao fica sem nada do harness: nenhum hook, nenhuma API, nenhum MCP, nenhuma ISSUE. Serve
    para usar o modelo em qualquer outra coisa.
