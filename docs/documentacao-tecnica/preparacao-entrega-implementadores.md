# Preparacao e entrega pelos implementadores

Revisao de 02/11/2026 motivada pela execucao da DRHOPERACAO-919. Esta revisao nao executa novamente a atividade nem altera seu repositorio de produto.

## Diagnostico confirmado

- A atividade selecionava Worker-Products, mas o escopo padrao Management do ExpertDeveloper podia redirecionar o prompt para outro repositorio. Alem disso, prompt e backend podiam receber workspaces diferentes.
- O caminho do worker-product estava cadastrado no Portal e existe no host local. A fila compartilhada permitia consumo em outro host. O registro de falha de workspace nao identifica suficientemente o host para atribuir sua causa com certeza.
- A lista de acoes nao esta em ordem cronologica: a resolucao bem-sucedida foi registrada antes da falha. Nao e correto afirmar que a falha foi necessariamente corrigida pela acao seguinte da lista.
- Os campos tracker e repository do projeto estavam nulos. O filtro de capacidades excluia habilidades Jira/Azure apesar dos vinculos do agente e das credenciais pessoais existentes.
- A preparacao de branch era atribuida a uma etapa de arquitetura ausente do plano. O desenvolvedor recebeu checkout em master e uma branch da ISSUE ja associada a outro worktree. Declarou bloqueio, sem implementar, validar ou entregar PR.

## Contrato corrigido

1. O repositorio vem dos subprojetos da atividade e dos caminhos ativos do dono no projeto do Portal. Um unico subprojeto selecionado prevalece sobre o escopo padrao do agente. Se houver varios, o escopo precisa selecionar um deles sem ambiguidade. Caminho ausente interrompe antes da chamada ao modelo e informa o host; nao ha busca por pastas alternativas.
2. Prompt e processo de execucao recebem o mesmo workspace resolvido. Na retomada, a identidade do dono e recuperada da execucao se nao houver usuario no contexto.
3. ExpertDeveloper e FrontendSpecialist recebem diretamente git-branch-setup, git-pr-open, descricao do PR e publicacao pelo provedor. Preparar Git e entregar pertencem ao mesmo passo. Delegar a Devops e opcional; Arquiteto nao e pre-requisito.
4. Conteudo e anexos das habilidades sao materializados a partir do banco atual do Portal. Copias locais antigas nao fornecem o procedimento. Falha da materializacao interrompe o passo.
5. O runtime nao cria worktree a partir de HEAD sem conhecer a classificacao da ISSUE. O implementador executa o procedimento injetado, preservando trabalho existente.

## Base Git

| Classificacao confirmada pelo tracker | Base remota permitida | Destino do PR |
|---|---|---|
| hotfix | origin/master; origin/main quando master nao existir | Mesma base |
| normal | dev/develop cadastrada; senao origin/dev, depois origin/develop | Mesma base |

Para uma branch nova: verificar o repositorio do Portal e o estado do Git; fetch com prune; selecionar a base permitida; pull com fast-forward; criar a branch da ISSUE da referencia remota atualizada. Uma configuracao targetBranch=master nao autoriza usar master em atividade normal.

Branch existente exige consultar os worktrees do mesmo repositorio, comprovar a identidade por git-common-dir e reutilizar o checkout valido da ISSUE. Registro de worktree sem diretorio e impedimento concreto; nao apagar registros nem recriar a branch automaticamente. Registrar classificacao, base_branch, base_sha e caminho utilizado nos artefatos.

A consulta somente leitura ao Jira confirmou DRHOPERACAO-919 com tipo Manutencao. A regra vigente da habilidade jira-connector do Portal classifica esse tipo como hotfix. Portanto master e uma base permitida para esta ISSUE; estar com master aberta nao comprova preparacao da branch. Story/Tarefa/Bug sem label hotfix seguem dev/develop.

## Atualizacao dos cadastros

- M080 (1.79.0): indice da fila local. O codigo correspondente estava no commit 4ff17ee5 fora de develop e foi incorporado nesta revisao. A fila LocalWorker exige maquina e conta do processo; os caminhos das CLIs sao relidos do Portal.
- M081 (1.80.0): instrucao e habilidades dos implementadores; preambulo do runtime; procedimentos de branch/PR; campos de capacidades ausentes recuperados de provedores inequivocos ja cadastrados nas configuracoes pessoais. Preserva campos explicitos e personalizacoes nao relacionadas.
- M082 (1.81.0): mensagens dos guards deixam de exigir Arquiteto ou Devops. A regra de criacao reconhece implementadores, Arquiteto e Devops, mantendo o nome da ISSUE.

As projecoes .ai, .agents e .claude nao sao editadas manualmente. A sessao de revisao permanece com harness desligado.

## Evidencias e limites

Os artefatos locais da revisao estao em data/hr-peoplebudget/out/DRHOPERACAO-919/evidencias/: snapshots anteriores e posteriores dos cadastros, validacao-portal-runtime.json e validacao-politica-git.json. O probe de runtime usa os dados historicos da atividade preservados no snapshot e os cadastros atuais do banco; nao cria execucao nem chama modelo. Confere ambos os implementadores, repositorio, habilidades e catalogo de ferramentas, e consulta o tipo atual da ISSUE pelo cliente de integracao do produto.

A validacao Git executa o bloco da habilidade em repositorios temporarios com remoto local: normal com targetBranch=master deve nascer de origin/dev; hotfix com targetBranch=dev deve nascer de origin/master. Nenhuma branch real do produto e alterada.

Uma execucao completa da ISSUE continua sendo a validacao integrada final de desenvolvimento, testes e PR. Esta revisao prepara e verifica os contratos e o runtime sem afirmar que houve essa entrega.

Validacao desta revisao: 5.824 testes backend aprovados, sem falhas; build da solucao sem erros. As migracoes 1.80.0 e 1.81.0 foram aplicadas e conferidas no banco. O probe confirmou 11 habilidades no ExpertDeveloper e 12 no FrontendSpecialist, incluindo preparacao, entrega, Jira e Azure; ambos recebem devops_pr_context, repo_create_branch e repo_pull_request_write. A resolucao inicial e a de cada passo apontaram para o worker-product do Portal.

API, RAG e Worker foram recompilados e reiniciados a partir de develop. Os processos e as portas foram conferidos; isso nao substitui uma execucao integrada. O worktree ja existente da DRHOPERACAO-919 pertence ao mesmo git-common-dir do repositorio cadastrado e contem sete arquivos modificados, preservados sem intervencao nesta revisao. A retomada deve reutilizar e conferir esse trabalho, sem recriar a branch.
