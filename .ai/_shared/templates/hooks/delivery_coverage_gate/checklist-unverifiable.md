<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: checklist-unverifiable).
  A API do orquestrador nao respondeu: o checklist obrigatorio da execucao nao foi conferido.
  Variaveis: {{ISSUE}}, {{EXECUTION}}, {{DETAIL}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] {{ISSUE}}: nao foi possivel conferir o checklist obrigatorio da execucao {{EXECUTION}} ({{DETAIL}}). Confira a API do orquestrador e a sessao do Portal. Com a API de volta, leia com checklist_get e marque os itens pendentes com checklist_check; se todos ja estao marcados, o end-activity aceita --force-close --reason informando isso.
