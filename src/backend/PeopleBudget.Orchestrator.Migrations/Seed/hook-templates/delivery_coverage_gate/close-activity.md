<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: close-activity).
  Entrega completa (PR e comentario no tracker) com a execucao ainda aberta no Portal.
  Variaveis: {{ISSUE}}, {{URLS}}, {{COMMENT}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] Entrega completa: feche a atividade no Portal com `ma-hooks track_activity end-activity --issue {{ISSUE}} --status completed` (ou workflow_api_complete_execution). PRs: {{URLS}}; comentario no tracker: {{COMMENT}}. O end-activity grava esse resumo no veredito final da execucao.
