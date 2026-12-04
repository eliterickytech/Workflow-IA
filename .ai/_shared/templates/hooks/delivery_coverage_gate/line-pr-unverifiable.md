<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: line-pr-unverifiable).
  A API do orquestrador ou o provedor nao respondeu: o PR nao foi verificado.
  Variaveis: {{REPO}}, {{BRANCH}}, {{BASE}}, {{DETAIL}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: nao foi possivel verificar o PR de {{BRANCH}} para {{BASE}} ({{DETAIL}}). Confira a API do orquestrador e o PAT do repositorio em Configuracao pessoal e repita; se o PR certo existe, encerre com --force-close --reason informando o numero dele.
