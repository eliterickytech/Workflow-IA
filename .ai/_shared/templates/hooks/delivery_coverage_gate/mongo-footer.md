<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: mongo-footer).
  Rodape das pendencias da linha de base MongoDB: como liberar sem captura.
  Variaveis: {{ISSUE}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
Diff sem efeito em consulta (renomeacao, log, mapeamento sem mudanca de filtro, ordenacao, projecao ou pipeline)? Peca ao MongoDbSpecialist para registrar status no-impact com a triagem: isso libera o gate. Consulta mantida sem alteracao fica com changeStatus unchanged ou recommended e nao exige captura. A heuristica considera arquivos .cs fora de testes e migrations que usam o driver (IMongoCollection, Builders, FilterDefinition, IAggregateFluent, AsQueryable) ou arquivos de repositorio/consulta com Find, Aggregate, CountDocuments ou Filter.
