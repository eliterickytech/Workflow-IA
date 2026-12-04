<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: mongo-line-not-comparable).
  Capturas antes e depois nao comparaveis (ambiente, cenario ou nReturned diferentes, ou sem explain).
  Variaveis: {{REPO}}, {{QUERY}}, {{COLLECTION}}, {{SCENARIO}}, {{DETAIL}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: consulta {{QUERY}} ({{COLLECTION}}) com antes e depois nao comparaveis: {{DETAIL}}. Repita a captura com mongo_review_capture no mesmo ambiente, tenant e cenario {{SCENARIO}}, com o mesmo nReturned, e registre numa nova revisao.
