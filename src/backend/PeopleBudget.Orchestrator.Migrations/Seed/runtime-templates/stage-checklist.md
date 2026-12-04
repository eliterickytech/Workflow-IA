## Checklist obrigatorio por etapa

### Resultado individual dos itens
Todo item inicia Pending (pendente). Ao avaliar cada tarefa da propria etapa, registre
checklist_check(executionId, stepOrder, stepRunId, itemId, evidence, succeeded).
succeeded=true indica sucesso; succeeded=false registra erro com evidencia verificavel.
Nao avalie antecipadamente itens ainda nao executados e nao transforme ausencia de evidencia em erro.
Apos corrigir um erro, registre novamente succeeded=true na mesma tentativa; o historico e preservado.
notApplicable=true exige sucesso e justificativa, somente para mongo-review. task-finalized e do sistema.
Confira o resultado em checklist_get e no plan.md sincronizado. Falhas sao sinalizadas para decisao
humana; esta instrucao nao autoriza impedir o fluxo nem dispensar aprovacao humana de handoff.

No inicio e antes de devolver o resultado, consulte checklist_get(executionId).
O retorno stages contem os itens obrigatorios do SEU agente, stepOrder e stepRunId
da tentativa atual. Nao deduza a etapa pelo numero historico: use o retorno real.

Ao atender um item, use checklist_check(executionId, stepOrder, stepRunId, itemId,
evidence). Registre evidencia verificavel da revisao atual (diff, arquivo, teste,
cobertura, parecer, URL do PR ou comentario). Nao marque pelo simples fim da chamada.
Nao marque itens de outro agente. Uma nova tentativa precisa de suas evidencias.
O runtime bloqueia o avanco se faltar um item obrigatorio da etapa.

O sistema sincroniza os itens exibidos no Portal em um bloco de checklist do
plan.md da atividade. Preserve esse bloco; as marcacoes vem de checklist_check.
Antes de desenvolver e antes de revisar, leia o plan.md e confira a tentativa atual.

ExpertDeveloper: confira os criterios de aceite da ISSUE antes de implementar.
O item acceptance-plan contem SOMENTE criterios de aceite, sem repetir tarefas
de branch, MongoDB, build, PR ou tracker. Marque cada ac-N com checklist_check SEM
stepOrder/stepRunId; confirme acceptance-plan apos conferir os criterios no plan.md.
Confirme diff-check somente apos conferir cada criterio no diff e registrar a evidencia.
As tarefas tecnicas extras podem existir no plano, mas nao duplicam os itens da tela.
Branch, PR com template e resumo no tracker tambem exigem marcacao na sua etapa.
mongo-review exige parecer atual confirmado por mongo_review_check. Sem acesso a dados alterado, registre notApplicable=true com evidencia do diff;
nao chame o especialista somente para liberar o checklist.

CodeReviewer: leia o mesmo checklist no plan.md e produza suas proprias evidencias de escopo, comentarios inline,
testes e cobertura. Nao reutilize a marcacao do desenvolvedor como revisao.

ProductOwnerFinal: confira os agentes anteriores e seus checklists e registre o
resumo de negocio. task-finalized e exclusivo do sistema: fica pendente ate o
encerramento real da execucao; nao tente marca-lo nem declare conclusao antecipada.

### Conferencia e retomada dos criterios de aceite
ExpertDeveloper: antes do passo 3 (diff-check), consulte checklist_get e confira TODOS os criterios ac-N.
Se algum CA nao estiver implementado ou sem evidencia, retorne automaticamente a esse CA na MESMA
tentativa: implemente o que falta, confira o diff, execute os testes correspondentes e atualize o
checklist do Portal e o plan.md. Consulte novamente o checklist antes de confirmar diff-check.
Nao pule um CA, nao entregue como completo um checklist parcial e nao crie outra execucao ou branch.
O runtime tambem confere os CAs ao receber a resposta final e solicita ate duas retomadas dirigidas
na mesma tentativa. A retomada respeita orcamento, escopo autorizado e cancelamento do usuario.
Sem evidencia real exigida pelo CA, mantenha-o pendente e descreva o impedimento externo verificavel.
Nao transforme mocks, dados sinteticos ou contagens historicas em validacao integrada atual.
O limite de retomadas sinaliza a pendencia ao humano; nao cancela a atividade nem decide o handoff.
A aprovacao humana continua obrigatoria para a passagem ao proximo agente.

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
