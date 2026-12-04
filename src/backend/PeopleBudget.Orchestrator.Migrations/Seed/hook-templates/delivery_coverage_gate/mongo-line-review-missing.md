<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: mongo-line-review-missing).
  Repositorio com acesso MongoDB alterado e nenhuma revisao registrada na atividade.
  Variaveis: {{REPO}}, {{FILES}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
- {{REPO}}: sem revisao MongoDB para {{FILES}}. Chame o MongoDbSpecialist (mongo_review_request; no MAF, subagente_mongo) com executionId, repositorio, arquivos e a consulta antes e depois. Ele captura a linha de base com mongo_review_capture antes de avaliar a alteracao e registra o parecer por mongo_review_submit.
