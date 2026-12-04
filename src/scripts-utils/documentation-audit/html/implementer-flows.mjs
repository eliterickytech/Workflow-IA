// Execucao de uma ISSUE pelos agentes implementadores. Os passos seguem as instrucoes gravadas
// nos agentes pelas migrations: tarefa (seed), subagente-devops (M053), mongo-review-required
// (M055, M072), ciclo-jira (M068, M073) e papel-subagente do DevopsEngineer (M073), mais o gate de
// entrega do harness (DeliveryCoverage) e o comentario de entrega do Portal (DeliveryTrackerPublisher).
export const implementerFlowsArtifactUrl = 'https://claude.ai/artifact/4hNsV1bCFnoGNvsqA5V6od?sk=fZFSB9KpIvqTZk2KdMUuow'

const deliverySteps = template => [
  ['CodeReviewer: parecer do diff', 'code-review.md gravado depois da ultima alteracao do diff; o gate do harness recusa sem ele.', 'gate de entrega, etapa 3'],
  ['Devops: commit, push e PR', `Devops faz commit, push e PR (${template}) para a base de origem e devolve o bloco PRS.`, 'tarefa 8, papel-subagente (M073)'],
  ['Jira: comentario de entrega', 'jira_create_comment (ou jira_update_comment) depois do PR: resumo, evidencias e o link de cada PR.', 'ciclo-jira, item 7 (M073)'],
  ['Jira: lancar horas', 'jira_get_worklogs para nao duplicar e jira_create_worklog com as horas trabalhadas.', 'ciclo-jira, item 3'],
  ['Fechar a atividade', 'Harness: end-activity (envia os tokens e reaplica o gate). Portal: o MAF conclui e comenta os PRs.', 'ciclo-jira, item 7; gate, etapa 6'],
]

export const implementerFlows = [
  {
    id: 'backend',
    title: 'ExpertDeveloper (Backend) executando uma ISSUE',
    steps: [
      ['Jira: ler e entender a ISSUE', 'jira_get_issue e jira_download_attachments; pergunta antes de codar se algo bloquear.', 'ciclo-jira, item 1'],
      ['Jira: comentar o plano', 'jira_create_comment com o entendimento e o plano.', 'ciclo-jira, item 2'],
      ['MongoDB: registrar a revisao', 'mongo_review_require com executionId e repositorios.', 'mongo-review-required, item 1'],
      ['Devops: pedir a branch', 'subagente_devops cria {ISSUE} pela git-branch-setup: hotfix de master/main, normal de develop/dev.', 'subagente-devops, item 1'],
      ['MongoDB: linha de base', 'Antes de alterar consulta, mongo_review_capture do formato atual em DEV, com cenario nomeado e explain.', 'mongo-review-required, item 2 (M072)'],
      ['Implementar e testar', 'Padroes da stack, pontos de mudanca do tecnico.md, testes de sucesso, falha e borda; build e testes verdes.', 'tarefa 1 a 5'],
      ['MongoDB: parecer do especialista', 'Stage dos arquivos e subagente_mongo: captura o depois no mesmo cenario e registra o parecer.', 'mongo-review-required, itens 3 a 5'],
      ...deliverySteps('backend-pr-description'),
    ],
  },
  {
    id: 'frontend',
    title: 'FrontendSpecialist executando uma ISSUE',
    steps: [
      ['Jira: ler e entender a ISSUE', 'jira_get_issue e jira_download_attachments; pergunta antes de codar se algo bloquear.', 'ciclo-jira, item 1'],
      ['Jira: comentar o plano', 'jira_create_comment com o entendimento e o plano.', 'ciclo-jira, item 2'],
      ['Devops: pedir a branch', 'subagente_devops cria {ISSUE} pela git-branch-setup: hotfix de master/main, normal de develop/dev.', 'subagente-devops, item 1'],
      ['Mapear o impacto', 'Componentes de referencia, servicos, rotas e models espelhando os DTOs do backend.', 'tarefa 1 e 2'],
      ['Implementar na UI', 'Arquivos reais, i18n completo; figma-design e playwright-browser quando a ISSUE pedir.', 'tarefa 3 e 4'],
      ['Specs e gates verdes', 'Sucesso, falha e borda; lint, build, testes e cobertura verdes; evidencias no relatorio.', 'tarefa 5 a 7'],
      ...deliverySteps('frontend-pr-description'),
    ],
  },
]

// Participantes das raias. O Portal aparece como destino do registro de tokens e do fechamento.
export const sequenceParticipants = [
  { id:'agente', label:'Agente', sub:'Backend ou Frontend' },
  { id:'jira', label:'Jira', sub:'tools jira_*' },
  { id:'devops', label:'DevopsEngineer', sub:'subagente_devops' },
  { id:'mongo', label:'MongoDbSpecialist', sub:'subagente_mongo' },
  { id:'review', label:'CodeReviewer', sub:'code-review.md' },
  { id:'portal', label:'Portal', sub:'API, gate e execucao' },
]

const closing = gate => [
  { section:gate, gate:true },
  { from:'agente', to:'review', label:'pede o parecer do diff (criterio por criterio)' },
  { from:'review', to:'agente', label:'code-review.md: APROVADO ou ajustes', reply:true },
  { from:'agente', to:'devops', label:'commit, push e PR para a base de origem' },
  { from:'devops', to:'portal', label:'PR no provedor pelo gateway /mcp' },
  { from:'devops', to:'agente', label:'bloco PRS: URL real de cada PR', reply:true },
  { from:'agente', to:'jira', label:'jira_create_comment: resumo + links dos PRs' },
  { from:'agente', to:'jira', label:'jira_create_worklog (horas, sem duplicar)' },
  { from:'agente', to:'portal', label:'end-activity: tokens, gate e conclusao' },
  { from:'portal', to:'jira', label:'MAF: comentario de entrega se ainda faltar' },
]

export const implementerSequences = [
  {
    id: 'backend',
    participants: sequenceParticipants,
    title: 'Sequencia do ExpertDeveloper (Backend)',
    rows: [
      { section:'Entendimento e preparacao' },
      { from:'agente', to:'jira', label:'jira_get_issue e anexos' },
      { from:'agente', to:'jira', label:'jira_create_comment: entendimento e plano' },
      { from:'agente', to:'portal', label:'mongo_review_require (executionId, repos)' },
      { from:'agente', to:'devops', label:'criar a branch {ISSUE}' },
      { from:'devops', to:'agente', label:'base_branch e base_sha (branch-base.md)', reply:true },
      { section:'Implementacao com linha de base MongoDB' },
      { from:'agente', to:'mongo', label:'linha de base: captura antes em DEV' },
      { from:'agente', to:'agente', label:'implementa, build e testes verdes' },
      { from:'agente', to:'mongo', label:'subagente_mongo com os arquivos staged' },
      { from:'mongo', to:'portal', label:'captura depois e parecer (mongo_review_submit)' },
      { from:'mongo', to:'agente', label:'parecer: applied, no-impact ou bloqueio', reply:true },
      ...closing('Gate de entrega: cobertura, linha de base MongoDB, parecer, PR, comentario e fechamento'),
    ],
  },
  {
    id: 'frontend',
    participants: sequenceParticipants.filter(p => p.id !== 'mongo'),
    title: 'Sequencia do FrontendSpecialist',
    rows: [
      { section:'Entendimento e preparacao' },
      { from:'agente', to:'jira', label:'jira_get_issue e anexos' },
      { from:'agente', to:'jira', label:'jira_create_comment: entendimento e plano' },
      { from:'agente', to:'devops', label:'criar a branch {ISSUE}' },
      { from:'devops', to:'agente', label:'base_branch e base_sha (branch-base.md)', reply:true },
      { section:'Implementacao (sem MongoDbSpecialist)' },
      { from:'agente', to:'agente', label:'impacto, UI, i18n, specs, lint, build e testes' },
      ...closing('Gate de entrega: cobertura, parecer, PR, comentario e fechamento'),
    ],
  },
]

export const implementerDifferences = [
  ['Skill jira-connector e tools jira_*', 'Sim', 'Sim'],
  ['Instrucao ciclo-jira (ler, comentar, horas, comentario de entrega com PRs)', 'Sim', 'Sim'],
  ['Subagente DevopsEngineer (branch, commit, push, PR, bloco PRS)', 'Sim', 'Sim'],
  ['Subagente MongoDbSpecialist e tools mongo_review_*', 'Sim, obrigatorio, com linha de base e explain antes/depois', 'Nao'],
  ['Etapa MongoDB no gate de entrega do harness', 'Sim, quando o diff altera acesso ao MongoDB', 'Nao se aplica'],
  ['Base do produto (product_db_*)', 'Sim', 'Nao'],
  ['Figma e Playwright', 'Nao', 'Sim'],
  ['Template do PR', 'backend-pr-description', 'frontend-pr-description'],
  ['Gates de qualidade', 'Build e testes', 'Lint, build, testes e cobertura'],
  ['Parecer do CodeReviewer, PR para a base de origem, comentario e fechamento', 'Sim', 'Sim'],
]
