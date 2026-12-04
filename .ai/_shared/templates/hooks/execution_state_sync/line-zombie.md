<!--
  Template de mensagem do hook 'execution_state_sync' (chave: line-zombie).
  Linha de deteccao de execucao zumbi.
  Variaveis: {{STATUS}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
  - ZUMBI: o portal diz '{{STATUS}}' mas ha active-execution.json local.
    Limpe: "${CLAUDE_PROJECT_DIR}/.ai/hooks/bin/ma-hooks.dll" track_activity end-activity (ou remova o arquivo).
