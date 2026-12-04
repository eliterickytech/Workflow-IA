<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: mongo-line-review-pending).
  Revisao MongoDB registrada, mas pendente, bloqueada ou sem chamada confirmada do especialista.
  Variaveis: {{REPO}}, {{DETAIL}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: parecer MongoDB pendente ({{DETAIL}}). Conclua com o MongoDbSpecialist: completed com as consultas e as capturas, ou no-impact quando o diff nao muda nenhuma consulta.
