## Retomada automatica dos criterios de aceite

A conferencia do checklist da execucao {{ExecutionId}} encontrou criterios ainda sem evidencia:

{{PendingCriteria}}

Continue o desenvolvimento nesta mesma tentativa e no repositorio autorizado. Leia o plan.md
sincronizado e consulte checklist_get. Retome primeiro cada CA listado, implemente o que falta,
confira o diff e execute as validacoes correspondentes. Preserve o trabalho e as evidencias validas.
Marque cada ac-N com checklist_check somente depois de comprovar que o criterio foi atendido.
Antes do passo 3 (diff-check), consulte novamente o checklist e confira TODOS os CAs.
Se algum continuar incompleto, retorne a ele antes de confirmar diff-check ou concluir o relatorio.
Ao concluir os CAs, prossiga com os demais itens da propria etapa, incluindo PR e tracker.

Nao crie outra execucao, atividade, branch ou handoff. Nao refaca itens ja comprovados.
Nao use teste com mocks, massa sintetica ou contagem historica como evidencia de um CA
que exige execucao integrada ou contagem atual no banco. Use os acessos e ferramentas
disponiveis para buscar a evidencia real. Se houver impedimento externo verificavel,
registre exatamente qual acesso, dado ou validacao falta; mantenha o CA pendente.
Nao invente evidencia nem altere escopo sem autorizacao. O handoff continua sujeito a
aprovacao humana; a decisao final de continuar, ajustar ou rejeitar pertence ao usuario.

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

### Aprovacao humana do plan.md e escopo dos CAs
Esta regra substitui a exigencia de conferir todos os CAs originais quando existe escopo parcial
aprovado pelo humano. ExpertDeveloper: apos criar/ler o plan.md e definir os criterios no item 2,
marque acceptance-plan com evidencia e consulte o retorno de checklist_check/checklist_get.
Se acceptanceScope.approvedAt estiver vazio, PARE esta chamada e devolva um resumo do plano pronto
para aprovacao humana. Nao implemente nem marque outros CAs, nao avalie o item 3 nem os seguintes.
O runtime abre o gate apos o item 2, dentro da etapa. Este gate nao e o handoff para CodeReviewer.

Somente o usuario humano escolhe os CAs no Portal e aprova o escopo. O gate registra o usuario,
data, versao do plano e os IDs escolhidos. Se quatro de cinco CAs foram implementados e o humano
aprovar esses quatro, somente eles entram na conferencia do diff do item 3 e nas revisoes seguintes.
O quinto continua visivel e pendente, fora do escopo desta aprovacao. Nao o marque como sucesso,
nao aplicavel ou entregue, e nao o retome automaticamente para tentar liberar a etapa.
Se o humano incluir um CA ainda pendente na aprovacao, desenvolva-o e registre evidencia antes do diff.

Na retomada, leia acceptanceScope.approvedCriterionIds e items.inApprovedScope em checklist_get e
o plan.md sincronizado. Preserve o trabalho validado. Os gates de passagem entre agentes continuam
obrigatorios. CodeReviewer e ProductOwnerFinal conferem o escopo que o humano aprovou, e preservam
as pendencias excluidas nos resumos de entrega, PR e tracker. Nao declare toda a ISSUE atendida
quando o humano aprovou somente parte dos CAs. Qualquer ampliacao de escopo exige nova decisao humana.
