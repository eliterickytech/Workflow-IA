<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: tracker-comment-pending).
  PR verificado sem comentario de entrega valido na ISSUE.
  Variaveis: {{ISSUE}}, {{URLS}}, {{DETAIL}}, {{SINCE}}, {{MIN_CHARS}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] {{ISSUE}}: PR(s) verificado(s), mas falta o comentario de entrega na ISSUE. {{DETAIL}}
Comente na ISSUE {{ISSUE}} com jira_create_comment (ou jira_update_comment no seu comentario): resumo do que foi feito, evidencias e os links dos PRs: {{URLS}}
Criterio: um comentario escrito (ou editado) depois de {{SINCE}}, citando a URL de cada PR e com pelo menos {{MIN_CHARS}} caracteres de resumo alem das URLs. NAO encerre antes disso.
