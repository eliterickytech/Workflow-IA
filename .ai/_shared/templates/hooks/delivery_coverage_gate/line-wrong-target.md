<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: line-wrong-target).
  PR da branch da ISSUE apontando para destino diferente da base de origem.
  Variaveis: {{REPO}}, {{BRANCH}}, {{BASE}}, {{PR}}, {{TARGET}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: PR #{{PR}} aponta para {{TARGET}}, mas a branch {{BRANCH}} saiu de {{BASE}}. Corrija o destino ou abra o PR certo para {{BASE}} pelo proprio implementador com a habilidade git-pr-open do Portal (Devops opcional).
