<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: mongo-header).
  Cabecalho das pendencias da linha de base MongoDB (diff Backend que altera acesso ao MongoDB).
  Variaveis: {{ISSUE}}, {{COUNT}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] {{ISSUE}}: o diff altera acesso ao MongoDB e a eficiencia ainda nao esta comprovada ({{COUNT}} pendencia(s)). Toda consulta alterada exige o parecer do MongoDbSpecialist e capturas antes e depois comparaveis (mesmo ambiente, cenario e nReturned), com o explain registrado pela propria captura. NAO encerre: execute cada item abaixo.
