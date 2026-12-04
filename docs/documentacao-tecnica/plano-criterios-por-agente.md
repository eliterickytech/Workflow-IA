# Planejamento por agente e repositorio

- [x] Persistir planos e tarefas por etapa, agente e repositorio, preservando os CAs originais e os registros legados.
- [x] Separar evidencias e aprovacoes humanas; nenhum agente pode concluir o CA ou a tarefa do outro.
- [x] Gerar um plan.md por implementador e um indice geral; validar somente o escopo aprovado da etapa.
- [x] Mostrar criterios, tarefas, planos e gates do backend e do frontend nas respectivas etapas.
- [x] Preparar instrucoes e ferramentas no seed e migration idempotente M102 (1.101.0), incluindo FrontendSpecialist. Aplicacao no ambiente pendente.
- [x] Validar dominio, servicos, serializacao, runtime, projecoes e frontend. Suite completa: 6.152 testes backend aprovados; apos os ajustes finais, 123 regressoes direcionadas aprovadas, incluindo dois casos novos. A alteracao final do hook foi validada na suite completa de hooks (871 aprovados, incluindo dois casos novos). Frontend: 227 testes e build aprovados. Zero falhas/ignorados nas suites executadas.
- [ ] Publicar/aplicar no ambiente e comprovar execucao real com backend e frontend. Esta sessao permanece sem harness e nao chama a API do orquestrador.

Um CA compartilhado usa o mesmo ID da ISSUE, com tarefas e evidencias independentes por implementador. CAs sem responsavel permanecem pendentes. O agente declara explicitamente o recorte antes de desenvolver; o humano aprova cada plano. O caminho do repositorio vem do runtime, nao de um argumento da LLM.

O indice geral permanece em `plan.md`. Os documentos exclusivos ficam em `plans/{stepOrder}-{agentName}/plan.md`. A API persiste o recorte em `execution_checklists.agentPlans`, com UUIDs no formato CSUUID existente, concorrencia otimista e evidencias por tentativa/revisao do plano. O gate humano apresenta tambem as tarefas propostas. Alteracoes invalidam a aprovacao anterior do plano; seus registros historicos permanecem.

Nao ha classificacao por palavras-chave nem redistribuicao silenciosa: backend e frontend selecionam seus CAs e descrevem tarefas no repositorio autorizado. Ausencia de impacto exige justificativa e aprovacao humana. Checklists antigos sem plano por agente continuam legiveis. Ao retomar um implementador, o runtime vincula a tentativa e o repositorio e exige seu novo planejamento, sem aproveitar marcacoes globais como evidencia da outra camada.

O ajuste humano de um implementador retorna a propria etapa, inclusive FrontendSpecialist. O fim de turno da CLI de um implementador lancado pelo Portal nao exige a entrega dos demais repositorios nem o fechamento da atividade: o runtime valida a propria etapa e abre o gate humano. A conclusao global e as sessoes manuais continuam com suas validacoes de entrega.

Evidencias locais ignoradas pelo Git: `logs/agent-plan-full-tests.log`, `logs/agent-plan-final-tests.log`, `logs/agent-plan-hooks-final-tests.log`, `logs/agent-plan-ui-full-tests.log` e `logs/agent-plan-ui-build.log`. A migration foi exercitada em MongoDB isolado, incluindo idempotencia e preservacao de instrucoes customizadas e historico. Nao foi aplicada no banco deste ambiente.

Para ativar: publicar API, Worker, Portal e hooks atualizados; aplicar M102 (1.101.0) pelo procedimento de migrations; sincronizar os cadastros. Na atividade em andamento, pedir ajuste do planejamento e retomar a propria execucao, sem criar outra atividade ou inventar aprovacoes. O piloto real do Portal e a conferencia visual continuam pendentes, pois esta sessao esta com o harness desligado. Alteracoes permanecem locais, sem commit ou push.
