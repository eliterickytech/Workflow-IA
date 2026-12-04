<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: checklist-pending).
  O checklist obrigatorio da execucao (linha do tempo no Portal) tem item pendente.
  Variaveis: {{ISSUE}}, {{EXECUTION}}, {{COUNT}}, {{ITEMS}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] {{ISSUE}}: checklist obrigatorio da execucao incompleto ({{COUNT}} item(ns) pendente(s)):
{{ITEMS}}
Leia com checklist_get (executionId {{EXECUTION}}). Sem criterios de aceite na ISSUE (item steps-pending), registre os passos com checklist_set_steps antes de implementar. Ao concluir cada item, marque com checklist_check (executionId, itemId, evidencia curta: branch e base, arquivo e teste, URL do PR, id do comentario na ISSUE). NAO encerre com item pendente e nao marque item que nao fez.
