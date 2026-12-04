<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: review-action-delegate).
  Como acionar o CodeReviewer quando ele existe como subagente na CLI.
  Variaveis: {{AGENT}}, {{SUBAGENT_FILE}}, {{ISSUE}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
delegue ao subagente {{AGENT}} ({{SUBAGENT_FILE}}) a revisao do diff da {{ISSUE}} pela skill code-review-quality-gate.
