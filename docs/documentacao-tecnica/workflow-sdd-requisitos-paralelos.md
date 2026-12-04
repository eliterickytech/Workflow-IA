# SDD com requisitos na entrada e implementacao por escopo

## Fluxo

1. RequirementsAnalyst le a ISSUE, anexos e documentacao existente.
2. Com documentacao aderente e certeza >= 80%, reutiliza o refinamento. Sem documento/medicao, ou abaixo de 80%, completa requisitos e cenarios na propria etapa. Lacunas seguem explicitas para decisao humana.
3. O humano aprova o handoff. O campo scope seleciona backend, frontend ou ambos. Sem escopo reconhecido, o retorno e para o analista esclarecer, sem assumir backend.
4. ExpertDeveloper e FrontendSpecialist executam simultaneamente quando ambos sao impactados, respeitando os limites de CLIs do host. Cada agente prepara branch, CAs, tarefas e evidencias do seu repositorio em plans/{ordem}-{agente}/plan.md.
5. Cada plano tem sua aprovacao humana. Os ramos aguardam suas decisoes antes da retomada conjunta. A revisao aguarda os handoffs dos ramos acionados.
6. Um Join AllOf converge as entregas; CodeReviewer revisa os dois escopos e ProductOwnerFinal faz o fechamento, sempre com handoff humano.

ProductOwner, SystemsArchitect e RoundtableFacilitator nao fazem parte deste SDD. Seus cadastros continuam disponiveis para outros usos.

## Metrica de entendimento

A fonte e SpecRefinement.Certainty, a mesma Certeza da IA exibida em Refinamento. A consulta e por ISSUE e projeto da execucao; documento, certeza, identificador, versao e data chegam juntos ao analista. Usa o refinamento valido mais recente, sem combinar texto novo com certeza antiga ou procurar notas em outro projeto.

80% e inclusivo. Um numero alto sem documento nao libera reaproveitamento. A certeza mede entendimento, nao prova implementacao dos criterios. A regra de publicacao do Refinamento permanece 100% ou consentimento humano para publicacao parcial.

## Persistencia e aprovacoes paralelas

O handoff principal e os adicionais sao persistidos na execucao. A decisao seleciona a etapa indicada e preserva o outro ramo. Enquanto houver outro handoff pendente, a execucao permanece aguardando aprovacao. As tentativas em andamento devem terminar antes de aprovar ou ajustar um handoff.

A gravacao da execucao usa persistenceRevision para recusar atualizacoes concorrentes desatualizadas. O operador pode atualizar a tela e decidir o gate restante, sem perder a aprovacao anterior. Na convergencia, os outputs e campos dos handoffs aprovados sao reunidos antes da revisao.

## Checklist de implementacao

- [x] Atualizar seed do SDD: analista na entrada, implementadores em paralelo, convergencia e revisao.
- [x] Remover arquiteto, PO inicial e mesa redonda do grafo SDD.
- [x] Consultar certeza/documentos do Refinamento com isolamento por projeto.
- [x] Injetar reaproveitamento a partir de 80% e refinamento completo abaixo do limite.
- [x] Publicar instrucoes e campos de escopo do analista via seed e migration M103 (1.102.0).
- [x] Preservar planos, gates e evidencias individuais dos implementadores.
- [x] Persistir handoffs simultaneos e retomar os ramos aprovados em conjunto.
- [x] Proteger gravacoes contra perda de aprovacao concorrente.
- [x] Concluir regressao automatizada final.
- [x] Aplicar migration e disponibilizar API/Worker atualizados.
- [ ] Sincronizar ambiente e validar uma execucao SDD real no Portal.

## Ativacao

Em 08/11/2026, com autorizacao do operador, foram aplicadas as migrations 1.100.0, 1.101.0 e 1.102.0. O catalogo e a instrucao do analista foram conferidos no banco, preservando os outros workflows e instrucoes personalizadas. Nenhuma execucao SDD estava ativa na verificacao previa.

Antes de aplicar a migration, encerre por decisao humana qualquer execucao SDD ativa. A migracao recusa renumerar o grafo enquanto houver execucao pendente, em andamento ou aguardando aprovacao. Depois publique API/Worker e execute a Sincronizacao do Ambiente. Novas execucoes usam o novo SDD.

API, RAG, Portal e Worker foram reiniciados com o codigo validado. A verificacao usou processos, portas e logs, sem ativar o harness desta sessao nem chamar seus endpoints. O backup verificado dos cadastros afetados esta em logs/migration-sdd-backup-20261108-195244, e o manifesto dos processos em logs/sdd-deployment-latest.json.

## Validacao realizada

Suite completa do backend aprovada: 6.173 testes, sem falhas ou testes ignorados. Apos a ultima guarda de compatibilidade do endpoint de aprovacao, a suite Application foi executada novamente: 1.438 testes aprovados, incluindo dois cenarios adicionais. Total atual validado: 6.175 testes.

Evidencias em logs/sdd-workflow-validated-tests.log e logs/sdd-workflow-approval-validation.log. Compilacao e testes usam --artifacts-path logs/sdd-workflow-artifacts e -p:PublishMaHooks=false, sem publicar hooks nem reiniciar servicos.

Os testes comprovam: limites 79/80/100; isolamento do documento por projeto; backend/frontend simultaneos; conclusao de um ramo enquanto o outro aguarda aprovacao; persistencia dos dois handoffs apos recarga; ajuste de um ramo preservando o outro; revisao unica com as duas entregas; planos somente dos escopos acionados; recusa de escrita desatualizada; migration idempotente sem renumerar execucao ativa. Os testes que alteram PATH foram isolados para nao interferir na descoberta do dotnet por outras classes.

A validacao de uma atividade SDD real no Portal e a Sincronizacao do Ambiente permanecem pendentes. A aplicacao das migrations e a subida dos servicos foram confirmadas; nao equivalem a essa validacao funcional.
