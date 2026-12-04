// Conteudo dos diagramas de arquitetura, do orquestrador e do encadeamento dos agentes (modulo
// 36-arquitetura-e-fluxos e pagina arquitetura-geral da documentacao tecnica). Coordenadas
// explicitas: boxSvg recusa caixa sobreposta, texto fora da caixa e rotulo sobre caixa.

export const architectureDiagram = {
  width: 1400, height: 720,
  zones: [
    { x:56, y:96, w:968, h:124, label:'Pessoas e sessoes' },
    { x:56, y:236, w:968, h:306, label:'Servidor .NET' },
    { x:56, y:560, w:968, h:140, label:'Banco do orquestrador' },
    { x:1064, y:96, w:312, h:604, label:'Externos e bases do produto' },
  ],
  boxes: [
    { x:80, y:124, w:420, h:82, tone:'portal', title:'Portal React (Vite)', lines:['Atividades, Painel, cadastros, Ajuda', 'Execucao ao vivo por SignalR'] },
    { x:540, y:124, w:460, h:82, tone:'portal', title:'CLIs dos devs', lines:['Claude Code, Copilot, Gemini CLI, Codex CLI', 'ma-hooks: hooks por evento e ponte mcp-proxy'] },
    { x:80, y:262, w:920, h:110, tone:'server', title:'API .NET', lines:[
      'REST com autenticacao e auditoria; SignalR em /hubs/orchestrator, /hubs/cli, /hubs/preflight',
      'Gateway MCP /mcp: tools nativas (jira_*, mongo_review_*, product_db_*, db_script_*) e terceiros',
      'Enfileira a execucao no MongoDB; change stream das execucoes vira evento SignalR'] },
    { x:80, y:420, w:280, h:106, tone:'server', title:'RAG.Api', lines:['Busca hibrida: vetores e BM25', 'Documentos, fontes e jobs', 'Escopo por projeto'] },
    { x:390, y:420, w:250, h:106, tone:'server', title:'Migrations', lines:['Scripts Mxxx versionados', 'Seed de agentes, skills,', 'tools, workflows, templates'] },
    { x:670, y:420, w:330, h:106, tone:'server', title:'Worker .NET', lines:['ExecutionWorker varre a fila', 'MAF: grafo, passos e gates', 'CLIs claude, gemini, codex, copilot'] },
    { x:80, y:592, w:920, h:96, tone:'data', title:'MongoDB do orquestrador', lines:[
      'Cadastros (agentes, skills, tools, workflows), atividades, execucoes e stepRuns com tokens',
      'Vetores do RAG, revisoes e capturas MongoDB, auditoria, scripts de banco'] },
    { x:1080, y:124, w:280, h:116, tone:'external', title:'Integracoes (MCP)', lines:['Jira, Azure DevOps', 'Datadog, Figma', 'Playwright, Microsoft Learn', 'markitdown, drawio'] },
    { x:1080, y:262, w:280, h:90, tone:'data', title:'Bases do produto', lines:['DEV e PROD, por tenant', 'mongodb-dev, mongodb-prod'] },
    { x:1080, y:372, w:280, h:90, tone:'data', title:'Banco de controle', lines:['peoplebudget, so leitura', 'pelos servidores mongodb-*'] },
    { x:1080, y:484, w:280, h:116, tone:'external', title:'Provedores LLM', lines:['Anthropic, OpenAI,', 'Google Gemini, GitHub Copilot', 'Geracao e embeddings'] },
  ],
  edges: [
    { points:[[290,206],[290,262]], both:true, label:'HTTP e SignalR', at:[300,240] },
    { points:[[770,206],[770,262]], label:'/mcp, track_activity, step-runs', at:[780,240] },
    { points:[[250,372],[250,420]], label:'busca e indexacao', at:[260,400] },
    { points:[[375,372],[375,592]], both:true, label:'cadastros e fila', at:[384,398] },
    { points:[[250,526],[250,592]], label:'vetores e BM25', at:[260,563] },
    { points:[[515,526],[515,592]], label:'aplica versoes', at:[525,563] },
    { points:[[835,526],[835,592]], both:true, label:'fila, passos e tokens', at:[845,563] },
    { points:[[1000,307],[1040,307],[1040,182],[1080,182]] },
    { points:[[1000,307],[1080,307]] },
    { points:[[1040,307],[1040,417],[1080,417]] },
    { points:[[1000,470],[1060,470],[1060,542],[1080,542]] },
  ],
}

export const agentsDiagram = {
  width: 1400, height: 760,
  zones: [
    { x:56, y:96, w:1288, h:140, label:'Refinamento (workflow SDD - Fullstack)' },
    { x:56, y:262, w:1288, h:140, label:'Implementacao' },
    { x:56, y:428, w:1288, h:140, label:'Subagentes e revisao' },
    { x:56, y:594, w:1288, h:140, label:'Gate final e entrega' },
  ],
  boxes: [
    { x:80, y:124, w:280, h:96, title:'ProductOwner', lines:['Le a ISSUE e os anexos', 'Contexto e criterios de aceite'] },
    { x:400, y:124, w:280, h:96, title:'RoundtableFacilitator', lines:['Mesa redonda com PO,', 'Analista e Arquiteto; ata'] },
    { x:720, y:124, w:280, h:96, title:'RequirementsAnalyst', lines:['Requisitos rastreaveis', 'Cenarios BDD'] },
    { x:1040, y:124, w:280, h:96, title:'SystemsArchitect', lines:['tecnico.md: onde alterar,', 'tarefas com aceite e testes'] },
    { x:200, y:290, w:440, h:96, tone:'server', title:'ExpertDeveloper (Backend)', lines:['ciclo-jira: le, comenta, horas e entrega', 'linha de base MongoDB antes de alterar'] },
    { x:760, y:290, w:440, h:96, tone:'server', title:'FrontendSpecialist (Frontend)', lines:['ciclo-jira: le, comenta, horas e entrega', 'Figma e Playwright quando a ISSUE pede'] },
    { x:80, y:456, w:300, h:96, title:'MongoDbSpecialist', lines:['So Backend, antes do commit', 'Capturas antes/depois e explain', 'Parecer applied ou no-impact'] },
    { x:460, y:456, w:460, h:96, title:'DevopsEngineer', lines:['Branch da base certa: master/main ou develop/dev', 'Commit, push e PR para a mesma base', 'Devolve o bloco PRS com a URL de cada PR'] },
    { x:1000, y:456, w:320, h:96, title:'CodeReviewer', lines:['code-review.md pelo diff', 'Exigido antes do PR no harness', 'Passo do MAF quando configurado'] },
    { x:80, y:622, w:300, h:96, tone:'muted', title:'Fora dos workflows atuais', lines:['TestingSpecialist, TestAutomation,', 'TestingValidator, ExecuteScriptsDB,', 'DatadogMonitor'] },
    { x:460, y:622, w:460, h:96, title:'ProductOwnerFinal', lines:['MAF: ultima fase dos workflows do catalogo', 'Valida o parecer tecnico e comenta no Jira'] },
    { x:1000, y:622, w:320, h:96, tone:'gate', title:'Entrega', lines:['Comentario na ISSUE com os PRs', 'Horas lancadas no Jira', 'Atividade concluida no Portal'] },
  ],
  edges: [
    { points:[[360,172],[400,172]] },
    { points:[[680,172],[720,172]] },
    { points:[[1000,172],[1040,172]] },
    { points:[[1180,220],[1180,248],[420,248],[420,290]], label:'tecnico.md', at:[560,244] },
    { points:[[980,248],[980,290]] },
    { points:[[420,386],[420,420]], arrow:false },
    { points:[[980,386],[980,420]], arrow:false },
    { points:[[300,420],[1160,420]], arrow:false },
    { points:[[300,420],[300,456]], label:'subagente_mongo (so Backend)', at:[310,446] },
    { points:[[690,420],[690,456]], label:'subagente_devops', at:[700,446] },
    { points:[[1160,420],[1160,456]], label:'parecer do diff', at:[1170,446] },
    { points:[[690,552],[690,622]], label:'PRs no campo prs', at:[700,592] },
    { points:[[920,670],[1000,670]] },
    { points:[[1160,552],[1160,622]], dashed:true, label:'harness: gate de entrega', at:[1170,592] },
  ],
}

export const orchestratorPortalFlow = [
  ['Criar a atividade', 'Em Atividades: ISSUE, projeto e repositorios. O workflow vem do catalogo sincronizado do banco.'],
  ['Sincronizacao e catalogo', 'Agentes, skills, tools e workflows vivem no banco; a Sincronizacao projeta .ai para as CLIs.'],
  ['Enfileirar a execucao', 'Executar no servidor grava a execucao pendente no MongoDB; a API nao executa o workflow.'],
  ['Worker reivindica (MAF)', 'ExecutionWorker varre a fila, reivindica a execucao e monta o grafo do workflow no MAF.'],
  ['Passos e gates de aprovacao', 'Cada passo compoe o agente do catalogo e para no gate configurado ate a decisao no Portal.'],
  ['Agentes e CLIs', 'O passo chama a CLI do provedor (claude, gemini, codex, copilot) e os subagentes por subagente_*.'],
  ['Tools pelo gateway MCP', 'Tools nativas e de terceiros (Jira, Azure DevOps, MongoDB) com a credencial do dono no banco.'],
  ['Conclusao', 'Tokens por passo gravados; comentario de entrega com os PRs no Jira; SignalR atualiza o Portal.'],
]

export const orchestratorHarnessFlow = [
  ['session_context (SessionStart)', 'ma-hooks injeta projeto e regras; check_workspace e execution_state_sync preparam a sessao.'],
  ['track_activity start-harness', 'Registra a ISSUE no Portal com o workflow Harness e grava a execucao ativa local.'],
  ['Hooks por evento', 'PreToolUse e PostToolUse aplicam guardas: mcp_gateway_only, file_scope_guard, mongo_review_guard.'],
  ['Tools pela ponte mcp-proxy', 'A CLI chama mcp__peoplebudget__{servidor}__{tool}; o gateway /mcp aplica perfil e credencial.'],
  ['usage_tracker', 'Stop, SubagentStop e SessionEnd leem a sessao da CLI e enviam tokens por etapa (PUT step-runs).'],
  ['delivery_coverage_gate (Stop)', 'Pendencia de entrega volta como instrucao: cobertura, MongoDB, parecer, PR e comentario.'],
  ['track_activity end-activity', 'Envia o consumo acumulado, reaplica o gate e conclui; --force-close --reason registra override.'],
]

export const deliveryGateFlow = [
  ['Cobertura do tecnico.md', 'Cada tarefa e repositorio do tecnico.md precisa de diff, ou de linha justificada no nao-aplicavel.md.'],
  ['Linha de base MongoDB', 'Diff Backend que altera acesso ao MongoDB exige parecer e capturas antes/depois comparaveis.'],
  ['Parecer do CodeReviewer', 'code-review.md gravado depois da ultima alteracao do diff.'],
  ['Commit, push e PR', 'Cada repositorio commitado, com push e PR da branch da ISSUE para a base do branch-base.md.'],
  ['Comentario no tracker', 'Comentario depois do PR, com a URL de cada PR e pelo menos 200 caracteres de resumo.'],
  ['Fechar a atividade', 'Com tudo cumprido, o gate pede end-activity ate a execucao estar concluida no Portal.'],
]
