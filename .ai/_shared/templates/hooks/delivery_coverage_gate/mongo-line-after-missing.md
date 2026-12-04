<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: mongo-line-after-missing).
  Consulta alterada com linha de base e sem captura depois.
  Variaveis: {{REPO}}, {{QUERY}}, {{COLLECTION}}, {{SCENARIO}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: consulta {{QUERY}} ({{COLLECTION}}) tem linha de base, falta o depois. Capture o depois com mongo_review_capture (cenario {{SCENARIO}}) com a alteracao disponivel em DEV e registre beforeCaptureId e afterCaptureId numa nova revisao (mongo_review_begin + mongo_review_submit, changeStatus applied).
