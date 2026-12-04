<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: end-activity-refused).
  Recusa do end-activity pelo gate de cobertura.
  Variaveis: {{ISSUE}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
[delivery_coverage_gate] end-activity recusado: a {{ISSUE}} nao pode ser concluida com as pendencias acima. Resolva-as e repita o comando. Excecao legitima (decisao do responsavel, item fora da ISSUE): encerre com motivo auditavel, que fica no veredito final da execucao e na telemetria:
ma-hooks track_activity end-activity --issue {{ISSUE}} --status completed --force-close --reason "<motivo>"
