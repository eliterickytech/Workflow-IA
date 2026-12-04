<!--
  branch_name_guard :: role-block
  Bloqueio por PAPEL: o agente do step nao tem atribuicao para criar branch.
  Vars: {{AGENT}} agente ativo · {{OWNER}} papel que prepara os repos · {{ISSUE}} issue ativa
-->
[branch_name_guard] Bloqueado: '{{AGENT}}' nao cria branch.
A preparacao pertence a {{OWNER}}, com a habilidade git-branch-setup do Portal.
O implementador prepara ou reutiliza a branch '{{ISSUE}}' antes de editar, sem depender de outra etapa.
