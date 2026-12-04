# Checklists por etapa e tentativa

O workflow Backend exibe os itens dentro de ExpertDeveloper (6), CodeReviewer (3)
e ProductOwnerFinal (3). As posicoes 1 de 3, 2 de 3 e 3 de 3 vem do plano da
execucao; os identificadores historicos dos steps permanecem preservados.

## Fonte e persistencia

- `StageChecklistPolicy`, no Domain, define os 12 itens. O DTO entrega essa mesma
  definicao para as tools e para o Portal, evitando listas divergentes no frontend.
- `execution_checklists.stageEvidence` guarda evidencia, agente, stepOrder,
  stepRunId, data e justificativa de nao aplicabilidade. A gravacao usa a mesma
  concorrencia otimista do checklist, sem regravar o documento inteiro da execucao.
- `checklist_get` entrega `stages`; `checklist_check` aceita `stepOrder` e
  `stepRunId` para marcar um item da propria etapa. A tentativa precisa estar aberta.
  Criterios `ac-N` e tarefas `step-N` continuam usando a chamada sem esses campos.
- As marcacoes de branch, PR e tracker da etapa do desenvolvedor atualizam tambem
  os respectivos fatos de entrega ja existentes. A tela mostra esses fatos uma vez.
- A politica obrigatoria e ativada nos checklists novos que possuem os agentes
  no plano. Documentos antigos mantem sua politica de encerramento anterior;
  nenhuma aprovacao de revisao e inventada para preencher o historico.

## Validacao

O desenvolvedor confere os criterios de aceite antes da implementacao. O item 2
contem somente esses criterios: nao repete branch, MongoDB, build, PR ou tracker.
Tarefas tecnicas extras podem permanecer no plano, sem compor esse item da tela.
A conferencia do diff exige evidenciar cada criterio. O item MongoDB exige
o parecer atual confirmado pelo servico de revisao, inclusive na triagem sem impacto;
`notApplicable` nao desvia essa verificacao.

CodeReviewer registra suas proprias evidencias de escopo, comentarios inline, testes
e cobertura. Uma tentativa nova nao herda marcacoes anteriores. Se o desenvolvimento
voltar a executar, evidencias anteriores de etapas seguintes ficam desatualizadas.

ProductOwnerFinal confere os agentes anteriores e registra o resumo de negocio.
`task-finalized` e calculado exclusivamente a partir do status Completed persistido;
o agente nao pode marca-lo. Ele nao e exigido antes do encerramento, evitando a
dependencia circular de precisar encerrar para poder encerrar.

O runtime MAF recusa o avanco de uma etapa com itens obrigatorios pendentes,
escalando a pendencia sem repetir automaticamente a implementacao. A conclusao
reconfere as etapas alem dos criterios de aceite. Passos tecnicos legados nao sao
um segundo gate oculto nas novas execucoes com politica por etapa.

## Apresentacao

O componente `StageChecklistPanel` mostra atendidos/total, sinal verde para atendido
e X vermelho para nao atendido, com evidencia ou motivo da pendencia. Os criterios
ficam recolhidos no planejamento do desenvolvedor. Nao ha uma
segunda lista global para execucoes com checklists por etapa.

`ExecutionStageTimeline` e compartilhado pela tela ao vivo e pelo detalhe da
execucao. O historico anterior sem etapas continua com sua apresentacao compativel.
As marcacoes sao somente leitura no Portal: o usuario nao consegue aprovar tarefas
apenas clicando em caixas.

Os tres agentes usam o mesmo card. O checklist fica visivel; relatos, erros e
tentativas aparecem ao clicar em `Etapa N de 3 - NomeDoAgente`. O resumo gigante
da ultima tentativa e o painel separado de loops foram removidos da tela ao vivo.
O historico de aprovacoes encerradas fica recolhido.

O cabecalho conta **etapas executadas**, inclusive chamadas com falha ou pedido de
ajuste, sem inflar a contagem por retentativas. Isso nao significa aceite. A tela
de detalhe separa essa medida das chamadas encerradas sem falha. Se so ExpertDeveloper
e CodeReviewer executaram e ProductOwnerFinal nao iniciou, o resultado e 2/3.

O subprojeto resolvido pelo Portal e gravado no stepRun antes de chamar o modelo.
Nao se deduz o destino pelo nome do agente. Em historico com uma unica selecao
explicita, a tela pode mostrar essa selecao indicando `definido na execucao`.

## Plano fisico compartilhado

O sistema escreve os mesmos itens em `plan.md`, no diretorio de entregas configurado.
Um bloco delimitado por `orchestrator-checklist:start/end` preserva o restante do
plano tecnico. Ha atualizacao no inicio, nas marcacoes e no encerramento. O agente
le o plano e marca pela tool; o CodeReviewer le esse mesmo checklist em seguida.
Antes de CADA chamada de agente, inclusive retomadas, o registro da tentativa
passa pelo mesmo servico de persistencia e sincronizacao. Assim, um `plan.md`
ausente e gerado antes de o modelo receber a atividade, com a tentativa atual.
Bloqueio de escrita, troca atomica e numero de versao impedem blocos duplicados e
sobrescrita por uma fotografia anterior. O item 2 contem somente itens `Criterion`.

## Catalogo e verificacao

A migracao M085 (1.84.0) atualiza a instrucao de checklist dos tres agentes e atribui
as tools de leitura e marcacao; preserva as demais instrucoes. O template versionado
e `Seed/runtime-templates/stage-checklist.md`. Nenhuma projecao `.ai` e editada.
A migracao M086 (1.85.0) atualiza essa instrucao para criterios sem tarefas duplicadas
e leitura do checklist fisico compartilhado no `plan.md`.

Testes cobrem persistencia BSON, isolamento de etapas e tentativas, invalidacao de
revisao antiga, impedimento de finalizar pelo agente, planejamento e gates. A
validacao visual usa `src/frontend/scripts/validate-stage-checklists.mjs`, com todas
as requisicoes de API e hubs interceptadas: ela nao executa agentes nem usa dados
reais. Capturas e relatorio ficam em `docs/assets/stage-checklists/`.

Validacao em 2026-11-03: build do backend sem erros; 5.864 testes backend
aprovados; 169 testes frontend aprovados; build frontend aprovado; quatro cenarios
visuais aprovados (desktop/celular, claro/escuro). Um teste do Painel Sprint
excedeu cinco segundos na primeira rodada concorrente; passou isoladamente e
na repeticao completa. A migracao 1.84.0 foi aplicada na base `workflow-ai`.

Atualizacao da apresentacao e do plano em 2026-11-03: 5.868 testes backend
aprovados (incluindo a repeticao dos 599 testes AgentFramework apos a protecao do
status terminal), 172 testes frontend e quatro cenarios visuais aprovados.
A migracao 1.85.0 foi aplicada. A execucao
`121f77e2-ee9b-45d9-b495-649d71c9745a` tem ExpertDeveloper e CodeReviewer
executados; ProductOwnerFinal nao iniciou. A contagem de passagem e 2/3.

O `plan.md` dessa atividade estava ausente neste checkout. Foi criado com o
checklist persistido e seus cinco criterios; isso nao recupera o conteudo tecnico
do plano anterior. A sincronizacao foi feita pelo utilitario do Worker, sem iniciar
seus hosted services nem chamar agentes:

```powershell
dotnet run --no-build --project src/backend/PeopleBudget.Orchestrator.Worker -- --sync-checklist-plan 121f77e2-ee9b-45d9-b495-649d71c9745a
```

O comando exige o host e a conta locais registrados na execucao. O caminho vem
do diretorio de entregas persistido; nao se procura outro repositorio em disco.

Esses testes validam o mecanismo. Nao comprovam que a correcao da DRHOPERACAO-919
foi entregue, revisada ou aceita; isso depende das evidencias de sua execucao real.
