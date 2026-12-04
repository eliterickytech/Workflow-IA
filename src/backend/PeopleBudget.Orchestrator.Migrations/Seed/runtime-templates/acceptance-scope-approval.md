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
