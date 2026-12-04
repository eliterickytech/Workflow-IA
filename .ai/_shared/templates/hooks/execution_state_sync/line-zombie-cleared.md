<!--
  execution_state_sync :: line-zombie-cleared
  O portal ja encerrou a execucao e sobrou estado local. O hook LIMPA sozinho: e uma
  decisao sem ambiguidade, nao precisa de acao humana. A linha so informa o que foi feito.
  Vars: {{STATUS}} status do portal
-->
  - ZUMBI RESOLVIDO: o portal diz '{{STATUS}}' e havia active-execution.json local. Removido.