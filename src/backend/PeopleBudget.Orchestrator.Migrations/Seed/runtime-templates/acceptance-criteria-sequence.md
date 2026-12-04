### Pre-requisitos dos itens 3 a 6 do ExpertDeveloper
Antes de avaliar diff-check, mongo-review, pull-request ou tracker-comment, TODOS os CAs ac-N
devem estar implementados e marcados com evidencia verificavel. A regra vale para succeeded=true
E succeeded=false. Um item posterior nao vira erro porque seu pre-requisito esta pendente:
ele permanece Pending, aguardando a conclusao dos CAs. Nao tente avancar registrando falha.
Ao receber a recusa da tool, retome imediatamente o ac-N indicado na mesma tentativa e consulte
o plan.md e checklist_get apos a correcao. So entao avalie o item posterior.
Se faltar ambiente, tenant, permissao ou dado real, descreva o impedimento especifico ao humano
e mantenha o CA e os itens dependentes pendentes. Nao substitua evidencia real por simulacao.
A consulta tecnica e a captura da linha de base MongoDB antes de editar continuam permitidas;
o item mongo-review do checklist so e avaliado apos concluir os CAs. O especialista pode auxiliar
a investigacao antes disso. Nao decida o handoff nem cancele a atividade: a decisao e humana.
