<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: delivery-header).
  Cabecalho das pendencias de entrega (commit, push e PR).
  Variaveis: {{ISSUE}}, {{COUNT}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] {{ISSUE}}: implementacao e parecer do CodeReviewer ok, mas a entrega nao terminou ({{COUNT}} pendencia(s)). Toda branch aberta para a ISSUE termina em PR para a MESMA base de onde saiu (master/main -> master/main, develop/dev -> develop/dev). NAO encerre: execute cada item abaixo.
