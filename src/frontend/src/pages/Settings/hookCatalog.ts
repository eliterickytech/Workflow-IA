// hookCatalog.ts - o que cada hook do harness faz, quando roda e um exemplo de uso.
// O nome do hook sozinho nao diz nada a quem le a tela de efetividade. A lista precisa
// acompanhar o despacho do ma-hooks: o teste HookCatalogCoverageTests (Hooks.UnitTests)
// falha quando um hook despachado fica sem entrada aqui.

export type HookGroup = 'Proteção' | 'Orquestração' | 'Contexto da sessão'

export interface HookInfo {
  /** Nome curto para a pessoa. */
  title: string
  group: HookGroup
  /** Momento em que a CLI dispara o hook (evento e, quando houver, ferramenta). */
  when: string
  /** O que o hook faz e por que existe. */
  description: string
  /** Situação concreta em que ele age. */
  example: string
  /** O que acontece quando a regra é violada. */
  effect: 'Bloqueia' | 'Avisa' | 'Injeta contexto' | 'Avisa e injeta contexto' | 'Registra'
  /** Hook que saiu do despacho e só aparece no histórico. */
  removed?: string
}

export const HOOK_CATALOG: Record<string, HookInfo> = {
  mongo_review_guard: {
    title: 'Revisao MongoDB antes do commit',
    group: 'Proteção',
    when: 'Antes do commit de uma atividade Backend com harness ligado.',
    description:
      'Confere se o MongoDbSpecialist revisou a versao atual dos arquivos preparados no Git. Alteracoes no index ou no HEAD invalidam o parecer anterior; entregas sem impacto MongoDB tambem precisam da triagem registrada.',
    example:
      'O Backend prepara a RIC-282 para commit: o hook exige um parecer atual sobre as consultas alteradas e bloqueia se os arquivos mudaram depois da revisao.',
    effect: 'Bloqueia',
  },
  session_context: {
    title: 'Contexto da sessão e pergunta do harness',
    group: 'Contexto da sessão',
    when: 'Início da sessão (também na retomada e na compactação).',
    description:
      'Faz a primeira pergunta da sessão, "Deseja utilizar o harness?", com o id da sessão já nos comandos de cada resposta. Com o harness ligado, injeta o contexto lido do banco: usuário, projeto ativo, subprojetos com o caminho local, workflows disponíveis e o estado do AGENTS.md e do PROJECT.md nesta máquina. Com o harness desligado, injeta só o aviso de sessão sem orquestrador.',
    example:
      'Você abre o Claude Code no hub: antes de qualquer coisa o modelo pergunta se vai usar o harness e, com "Sim", recebe a lista de subprojetos e workflows do HR-PEOPLEBUDGET.',
    effect: 'Injeta contexto',
  },
  check_workspace: {
    title: 'Sessão dentro do hub',
    group: 'Orquestração',
    when: 'Início da sessão.',
    description:
      'Confere se a sessão enxerga o hub do orquestrador (CLAUDE.md e a pasta .ai/). Se não enxerga, avisa que agentes, regras de negócio e configuração do projeto ficam fora de alcance.',
    example: 'A CLI foi aberta dentro de um repositório satélite isolado: a sessão começa com o aviso para abrir o workspace correto.',
    effect: 'Injeta contexto',
  },
  check_hooks_build: {
    title: 'Binário dos hooks atualizado',
    group: 'Orquestração',
    when: 'Início da sessão.',
    description:
      'Avisa quando o ma-hooks.dll em uso é mais antigo que o código dos hooks: alguém mudou um guardrail e não republicou o binário, e a sessão roda a regra antiga.',
    example: 'Depois de um merge que alterou um hook, a sessão avisa "ma-hooks.dll DEFASADO" e mostra o comando para republicar.',
    effect: 'Injeta contexto',
  },
  stack_doc_mirror: {
    title: 'Documento de stack espelhando o código',
    group: 'Orquestração',
    when: 'Início da sessão.',
    description:
      'Acusa documento de stack que copia a estrutura do código (um arquivo por projeto ou assembly). Esse tipo de documento envelhece sozinho e gasta contexto sem dizer nada que o código já não diga.',
    example: 'A pasta de stack de um subprojeto tem um .md com o nome de cada projeto da solution: a sessão recebe o alerta com a lista.',
    effect: 'Injeta contexto',
  },
  execution_state_sync: {
    title: 'Atividade local x Portal',
    group: 'Orquestração',
    when: 'Início da sessão.',
    description:
      'Compara a atividade registrada nesta máquina com o estado dela no Portal. Limpa o registro local quando a execução já terminou no Portal e expira a atividade abandonada há mais de 72 horas, para ela não seguir bloqueando os guardrails.',
    example: 'A atividade foi concluída no Portal ontem: na próxima sessão o estado local é limpo e o aviso diz por quê.',
    effect: 'Injeta contexto',
  },
  workflow_trigger_gate: {
    title: 'Gate de ISSUE e workflow',
    group: 'Orquestração',
    when: 'Envio de mensagem pelo usuário; e antes de escrever arquivo ou rodar comando de shell.',
    description:
      'Quando o pedido indica início de trabalho, injeta o gate: perguntar a ISSUE e o workflow antes de agir. E bloqueia a primeira ação que muda alguma coisa (escrever arquivo, mexer no git) enquanto não houver atividade registrada.',
    example: 'Você pede "corrige o bug da DRHOPERACAO-558" e o agente tenta editar um arquivo sem atividade aberta: a edição é bloqueada até a atividade ser registrada.',
    effect: 'Bloqueia',
  },
  file_scope_guard: {
    title: 'Escopo de arquivos da ISSUE',
    group: 'Orquestração',
    when: 'Antes de escrever arquivo ou rodar comando de shell, com atividade ativa.',
    description:
      'Com uma atividade ativa, só deixa escrever em arquivo citado na documentação da ISSUE (spec, plan, tasks, progress) ou na pasta de artefatos dela. Sem atividade, não age.',
    example: 'A ISSUE documenta mudança só no Worker e o agente tenta alterar um arquivo da UI: a escrita é bloqueada com o motivo.',
    effect: 'Bloqueia',
  },
  branch_name_guard: {
    title: 'Nome da branch = ISSUE',
    group: 'Orquestração',
    when: 'Antes de rodar comando de shell.',
    description:
      'Bloqueia criar branch (git checkout -b, git switch -c) com nome diferente da ISSUE ativa, ou criada por quem não é o agente autorizado a criar branch.',
    example: 'Com a ISSUE DRHOPERACAO-558 ativa, o comando "git checkout -b ajuste-rapido" é bloqueado; "git checkout -b DRHOPERACAO-558" passa.',
    effect: 'Bloqueia',
  },
  tool_approval_gate: {
    title: 'Aprovação de ferramenta',
    group: 'Orquestração',
    when: 'Antes de cada ferramenta, só nas CLIs abertas pelo orquestrador (não na sessão do operador).',
    description:
      'Leva a chamada de ferramenta do agente autônomo para o gate de aprovação do orquestrador e espera a decisão humana ou da política. Em qualquer falha, nega: nunca libera por erro.',
    example: 'Num step do MAF o agente tenta rodar um comando sensível: a execução para até alguém aprovar ou negar no Portal.',
    effect: 'Bloqueia',
  },
  memory_update_reminder: {
    title: 'Lembrete de memória da ISSUE',
    group: 'Orquestração',
    when: 'Fim de cada resposta do agente, com atividade ativa.',
    description: 'Lembra de registrar as lições aprendidas e a memória da ISSUE pela skill update-project-memory. No máximo uma vez por etapa.',
    example: 'Ao terminar uma resposta numa atividade aberta, o agente recebe o lembrete com o comando da skill já montado.',
    effect: 'Injeta contexto',
  },
  issue_closure_validator: {
    title: 'Checklist de fechamento da ISSUE',
    group: 'Orquestração',
    when: 'Fim de cada resposta do agente, perto do fechamento da atividade.',
    description:
      'Confere os critérios obrigatórios antes de fechar a ISSUE: cadastrada no Portal, ao menos um subprojeto, relatório executivo, lições aprendidas e memória. Avisa o que falta, sem bloquear, e não repete o checklist se nada mudou.',
    example: 'A atividade está pronta para fechar sem o arquivo de lições aprendidas: o agente recebe o checklist com esse item pendente.',
    effect: 'Avisa',
  },
  delivery_coverage_gate: {
    title: 'Cobertura da entrega antes de encerrar',
    group: 'Orquestração',
    when: 'Fim de cada resposta do agente (Stop, agentStop, AfterAgent) e no track_activity end-activity.',
    description:
      'Cruza as tarefas e os repositórios do tecnico.md com o diff real de cada repositório (base da branch, staged e untracked). Tarefa sem implementação vira instrução para o papel certo (Backend ou Frontend), e com a cobertura completa exige o parecer do CodeReviewer gravado depois da última alteração. Item fora da entrega só sai da lista com justificativa em nao-aplicavel.md.',
    example: 'O tecnico.md cita hr-peoplebudget-management na T03 e só o front foi alterado: o agente recebe "T03 (hr-peoplebudget-management, ...) sem implementação. Implemente como Backend" e continua o trabalho.',
    effect: 'Bloqueia',
  },
  gate_decision_reminder: {
    title: 'Gate aguardando decisão',
    group: 'Orquestração',
    when: 'Fim de cada resposta do agente.',
    description: 'Lembra que há um gate aguardando aprovação no Portal, uma vez por gate, para a execução não ficar parada sem ninguém ver.',
    example: 'O step 4 do workflow está em "Aguardando aprovação": o agente recebe o lembrete para avisar você.',
    effect: 'Injeta contexto',
  },
  verify_with_git_diff: {
    title: 'Relatório do subagente x diff real',
    group: 'Orquestração',
    when: 'Fim de um subagente.',
    description:
      'Injeta o git diff --stat do repositório em que o subagente trabalhou. O relatório do subagente é intenção, não prova: o diff mostra o que de fato mudou antes da validação.',
    example: 'O subagente diz que alterou 3 arquivos; o diff mostra 5. A diferença aparece antes de alguém aprovar.',
    effect: 'Injeta contexto',
  },
  usage_tracker: {
    title: 'Consumo da sessão no Portal',
    group: 'Orquestração',
    when: 'Fim de cada turno, fim de um subagente e fim da sessão, com execução ativa e harness ligado.',
    description:
      'Lê o transcript da CLI e envia ao Portal o acumulado da etapa: tokens (entrada, saída e cache), voltas e ferramentas usadas. A sessão principal e cada subagente viram etapas próprias da execução. Reenviar o acumulado não duplica nada. Sem transcript (Copilot), registra só a etapa, com tokens zero; o custo aparece como n/r porque a CLI não informa dólar.',
    example:
      'A sessão do harness na RIC-282 termina um turno: a execução passa a mostrar 1,2M tokens e "Read x12, Bash x5, Edit x3" na etapa Harness, e uma etapa Explore para o subagente.',
    effect: 'Registra',
  },
  mcp_gateway_only: {
    title: 'MCP só pelo gateway',
    group: 'Proteção',
    when: 'Antes de cada ferramenta MCP.',
    description:
      'Só deixa executar tool MCP que vem do gateway /mcp da API. Conectores pessoais da conta e plugins da CLI ficam bloqueados: usariam credencial que o Portal não gerencia e não deixariam registro.',
    example: 'O agente tenta usar um conector do Notion configurado na conta pessoal: a chamada é bloqueada; a mesma tool via gateway "peoplebudget" passa.',
    effect: 'Bloqueia',
  },
  commit_no_verify_enforcer: {
    title: 'Commit com -n',
    group: 'Proteção',
    when: 'Antes de rodar comando de shell.',
    description: 'Bloqueia git commit sem -n (--no-verify). Os repositórios do ecossistema usam -n para não disparar o pre-commit que reformata arquivos fora do escopo.',
    example: '"git commit -m \'ajuste\'" é bloqueado; "git commit -n -m \'ajuste\'" passa.',
    effect: 'Bloqueia',
  },
  push_guard: {
    title: 'Push protegido',
    group: 'Proteção',
    when: 'Antes de rodar comando de shell.',
    description:
      'Bloqueia git push direto para develop, dev, main ou master e push --force em branch compartilhada: código entra por branch da ISSUE e PR. Ao abrir PR com descrição inline, avisa do template obrigatório.',
    example: '"git push origin develop" é bloqueado; "git push origin DRHOPERACAO-558" passa.',
    effect: 'Bloqueia',
  },
  no_inline_comments: {
    title: 'Sem comentário inline em C#',
    group: 'Proteção',
    when: 'Antes de escrever arquivo.',
    description: 'Bloqueia comentário inline (// ou /* */) em código C#; o único comentário permitido é o XML doc (///). Olha só o trecho escrito agora, nunca o código legado.',
    example: 'O agente escreve "var x = 1; // ajuste" num .cs: a escrita é bloqueada.',
    effect: 'Bloqueia',
  },
  ascii_markdown_guard: {
    title: 'Markdown sem acentos',
    group: 'Proteção',
    when: 'Depois de escrever arquivo .md.',
    description: 'Avisa quando o trecho recém-escrito num .md tem acentos: documentação nova é em ASCII, porque a escrita das CLIs corrompe caracteres multibyte.',
    example: 'O agente grava "configuração" num .md: o aviso mostra o caractere e pede a forma sem acento.',
    effect: 'Avisa',
  },
  skill_mirror_guard: {
    title: 'Skill só pelo Portal',
    group: 'Proteção',
    when: 'Antes de escrever arquivo.',
    description: 'Bloqueia escrita em .claude/skills e .github/skills: são cópias geradas pela sincronização, e o que for escrito ali se perde. Skill se cadastra e edita no Portal.',
    example: 'O agente tenta editar .claude/skills/jira-connector/SKILL.md: a escrita é bloqueada com o caminho certo.',
    effect: 'Bloqueia',
  },
  no_inline_issue_id: {
    title: 'Sem código de ISSUE no código',
    group: 'Proteção',
    when: 'Depois de escrever arquivo.',
    description: 'Avisa quando o trecho escrito põe o código de uma ISSUE em comentário no código-fonte: o git blame e a descrição do PR já guardam essa ligação.',
    example: 'O agente escreve "// DRHOPERACAO-558" num .cs: o aviso pede para tirar.',
    effect: 'Avisa',
  },
  secret_scan: {
    title: 'Segredo em arquivo',
    group: 'Proteção',
    when: 'Depois de escrever arquivo.',
    description:
      'Procura segredo no trecho escrito: JWT, chave da AWS e chave privada sempre; senha e string de conexão por heurística, ignorando placeholders e arquivos de exemplo; e log que imprime senha ou token.',
    example: 'O agente grava uma connection string com senha num appsettings: o aviso aponta a linha antes do commit.',
    effect: 'Avisa',
  },
  agent_definition_validator: {
    title: 'Definição do agente',
    group: 'Proteção',
    when: 'Depois de escrever arquivo.',
    description: 'Avisa quando um arquivo .agent.md está sem as instruções ou os guardrails do papel.',
    example: 'Ao criar um arquivo .agent.md, o hook indica quais arquivos do papel estão faltando.',
    effect: 'Avisa',
  },
  prettier_pollution_detector: {
    title: 'Arquivos reformatados no merge',
    group: 'Proteção',
    when: 'Depois de rodar comando de shell (git merge).',
    description: 'Depois de um merge da origin/dev, avisa sobre arquivos alterados fora do escopo: o pretty-quick reformata arquivos que a ISSUE não tocou.',
    example: 'Após "git merge origin/dev" aparecem 12 arquivos só com formatação: o aviso lista quais reverter.',
    effect: 'Avisa',
  },
  model_call_budget: {
    title: 'Teto de chamadas ao modelo',
    group: 'Proteção',
    when: 'Antes de cada chamada ao modelo (Gemini); o envio de mensagem zera a contagem.',
    description: 'Conta as chamadas ao modelo dentro de uma mesma mensagem e bloqueia acima do teto, para um laço do agente não consumir chamadas sem fim.',
    example: 'O agente entra em laço tentando a mesma correção: ao passar do teto, a próxima chamada ao modelo é barrada.',
    effect: 'Bloqueia',
  },
  session_end_closure: {
    title: 'Step aberto no fim da sessão',
    group: 'Orquestração',
    when: 'Fim da sessão.',
    description: 'Avisava quando a sessão terminava com um step registrado à mão ainda aberto.',
    example: '—',
    effect: 'Injeta contexto',
    removed: 'Removido: o registro manual de steps saiu. Workflow executa no MAF, que grava cada step ele mesmo.',
  },
  workflow_step_close: {
    title: 'Lembrete de fechar step',
    group: 'Orquestração',
    when: 'Fim de cada resposta do agente.',
    description: 'Lembrava de fechar o step aberto à mão com track_activity end-step.',
    example: '—',
    effect: 'Injeta contexto',
    removed: 'Removido: o registro manual de steps saiu. Workflow executa no MAF, que grava cada step ele mesmo.',
  },
}

/** Hooks em uso: os do catálogo que não saíram do despacho. */
export const ACTIVE_HOOKS = Object.entries(HOOK_CATALOG)
  .filter(([, info]) => !info.removed)
  .map(([name]) => name)
