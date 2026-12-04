<!--
  Template de mensagem do hook 'delivery_coverage_gate' (chave: warn-loop-limit).
  Aviso quando o anti-loop esgota os bloqueios para as mesmas pendencias.
  Variaveis: {{ISSUE}}, {{COUNT}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso.
-->
O fim do turno ja foi bloqueado {{COUNT}} vezes com as mesmas pendencias da {{ISSUE}}; daqui em diante o hook so avisa. O encerramento (ma-hooks track_activity end-activity) continua recusando ate resolver os itens ou registrar o motivo com --force-close --reason.
