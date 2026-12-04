<!--
  Template de mensagem do hook 'memory_update_reminder' (chave: context-memory).
  Lembrete de persistir memoria/licoes da ISSUE via skill 'update-project-memory'.
  Variaveis: {{ISSUE}}, {{ISSUE_SLUG}}, {{OUT_DIR}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
LEMBRETE [memory_update_reminder]: se esta sessao mudou algo relevante na ISSUE {{ISSUE}}, persista o aprendizado.

Rode a skill `update-project-memory` (fonte unica do formato e dos caminhos - nao reescreva o formato aqui):

  /update-project-memory hr-workflow-ai licao {{ISSUE}} -- <resumo do que mudou>

- Licao tecnica da ISSUE -> use `licao {{ISSUE}}` (grava em {{OUT_DIR}}/{{ISSUE}}/lessons-learned.md).
- Diretriz/decisao duravel -> troque `licao {{ISSUE}}` por `feedback` ou `project` (grava em data/memory/ + indice MEMORY.md).

Se nao houve mudanca significativa nesta sessao, ignore este lembrete.
