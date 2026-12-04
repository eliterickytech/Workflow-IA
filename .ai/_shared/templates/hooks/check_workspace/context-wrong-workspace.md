<!--
  Template de mensagem do hook 'check_workspace' (chave: context-wrong-workspace).
  Contexto de sessao iniciada fora do workspace.
  Variaveis: {{CWD}}, {{WORKSPACE_FILE}}, {{SLUG}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
================================================================
  AVISO: Esta sessao NAO foi iniciada a partir do workspace do
  orquestrador.

  Working dir atual: {{CWD}}

  Para acesso completo a:
    - projeto ativo (.ai/{{SLUG}}/PROJECT.md)
    - business rules (.ai/{{SLUG}}/stack/business-rules/)
    - agentes especialistas (.ai/_shared/agents/)
    - config do projeto (.ai/{{SLUG}}/config.json)

  ABRA o workspace correto:
    1. Atalho do desktop do workspace do ecossistema
    2. Ou: File > Open Workspace from File >
       {{WORKSPACE_FILE}}
================================================================
