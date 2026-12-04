<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: line-base-divergent).
  Base registrada diferente da base mais proxima pelo merge-base.
  Variaveis: {{REPO}}, {{BRANCH}}, {{BASE}}, {{DETAIL}}, {{BASE_FILE}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: a base registrada em {{BASE_FILE}} ({{BASE}}) diverge da base mais proxima pelo merge-base ({{DETAIL}}). Confirme de onde a branch {{BRANCH}} saiu e corrija o registro ou recrie a branch pelo git-branch-setup; o PR vai para a base registrada.
