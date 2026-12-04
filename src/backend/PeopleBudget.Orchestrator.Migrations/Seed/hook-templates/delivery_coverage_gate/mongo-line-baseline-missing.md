<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: mongo-line-baseline-missing).
  Consulta alterada sem captura de linha de base.
  Variaveis: {{REPO}}, {{QUERY}}, {{COLLECTION}}, {{SCENARIO}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: consulta {{QUERY}} ({{COLLECTION}}) sem linha de base. Capture a linha de base com mongo_review_capture (cenario {{SCENARIO}}) antes de alterar: formato da consulta da base, environment dev, mesmo tenant e limite. Depois aplique a alteracao, capture o depois no mesmo cenario e registre beforeCaptureId e afterCaptureId numa nova revisao (mongo_review_begin + mongo_review_submit, changeStatus applied).
