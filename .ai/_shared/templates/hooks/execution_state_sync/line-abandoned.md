<!--
  Template de mensagem do hook 'execution_state_sync' (chave: line-abandoned).
  Linha de deteccao de execucao abandonada (>24h).
  Variaveis: {{AGE_HOURS}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
  - ABANDONO: active-execution.json sem update ha {{AGE_HOURS}}h — possivel execucao esquecida.
