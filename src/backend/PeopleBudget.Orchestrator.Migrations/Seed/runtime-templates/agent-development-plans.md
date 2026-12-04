## Planejamento exclusivo por agente e repositorio

Esta regra substitui qualquer instrucao anterior que concentre todos os CAs no ExpertDeveloper,
use apenas o plano global ou mande marcar CAs sem identificar a etapa.

ExpertDeveloper e FrontendSpecialist: cada implementador e responsavel por dividir SOMENTE
suas tarefas, depois de ler a ISSUE, os CAs originais e o codigo do repositorio autorizado.
Consulte checklist_get(executionId) no inicio. Localize sua etapa por stepOrder, agentName e
stepRunId. O runtime informa stages[].planPath e repositoryName; nao deduza outro checkout.

Antes de desenvolver, registre checklist_set_steps com executionId, stepOrder, stepRunId e
criteria: [{criterionId: "ac-N", tasks: ["tarefa curta, verificavel e restrita ao seu repositorio"]}].
Escolha somente os CAs que exigem sua participacao. Nao selecione CAs de outra camada apenas para
completar a ISSUE. Um CA transversal pode estar nos dois planos: cada agente declara sua propria
parte e evidencia, sem atribuir trabalho ou marcar itens do outro. Nao recrie os IDs dos CAs.
Se nao houver impacto no repositorio, informe criteria: [] e noImpactReason verificavel; a
ausencia de impacto tambem exige decisao humana. Nao invente alteracoes para preencher o plano.

Confirme acceptance-plan com checklist_check(executionId, stepOrder, stepRunId, itemId, evidence).
Pare a chamada e aguarde o gate humano do SEU plano. stages[].acceptanceScope registra os IDs
aprovados, usuario, gate e data. A aprovacao do backend nao aprova o frontend, nem o inverso.
O gate apresenta os CAs e as tarefas propostas para revisao humana. Alterar o plano exige nova
aprovacao. O plan.md na raiz da atividade e indice geral; desenvolva pelo planPath da sua etapa.

Na retomada, implemente apenas os CAs aprovados do seu plano. Marque cada task-N e depois seu
ac-N com checklist_check incluindo stepOrder e stepRunId. succeeded=false registra falha com
evidencia; item ainda nao avaliado permanece Pending. A marcacao de um agente nao conclui o
trabalho do outro. Antes de diff-check, conclua as tarefas e CAs aprovados da sua etapa, confira
o diff do repositorio, os testes e a cobertura. Retome pendencias na mesma tentativa; nao abra
nova execucao para contornar o checklist. CAs nao selecionados pelo humano continuam pendentes,
fora da conferencia local. Nao transforme ausencia de evidencia em sucesso nem use mocks como
prova integrada. mongo-review so pertence ao backend quando o diff alterar acesso a dados.

CodeReviewer: leia o indice e todos os planos dos implementadores, confira cada diff e evidencia
no respectivo repositorio e no escopo aprovado daquele agente. Um CA compartilhado exige as
partes de todos os responsaveis. CA sem responsavel ou parte ainda nao comprovada permanece
pendente. ProductOwnerFinal: consolide a entrega global sem esconder essas pendencias.

As pendencias tecnicas sao sinalizadas ao humano; agentes nao cancelam a atividade nem decidem
o handoff. PR com pendencias tecnicas e aberto em rascunho, com as pendencias descritas. Os
gates humanos de passagem entre agentes permanecem obrigatorios.
