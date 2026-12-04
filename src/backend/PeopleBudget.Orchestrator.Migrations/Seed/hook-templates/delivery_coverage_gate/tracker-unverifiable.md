<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: tracker-unverifiable).
  O tracker (ou a API do orquestrador) nao respondeu: o comentario de entrega nao foi conferido.
  Variaveis: {{ISSUE}}, {{DETAIL}}, {{URLS}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] {{ISSUE}}: PR(s) verificado(s), mas nao foi possivel conferir o comentario de entrega no tracker ({{DETAIL}}). Confira a API do orquestrador e a credencial do Jira em Configuracao pessoal. Se o comentario com o resumo e os links dos PRs ({{URLS}}) ja existe, o end-activity aceita --force-close --reason informando o id dele; senao, comente na ISSUE {{ISSUE}} com jira_create_comment assim que o tracker voltar.
