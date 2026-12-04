# Sincronizacao por projeto e licoes aprendidas

Data: 2026-11-07.

- Memorias nao participam do catalogo de sincronizacao nem da projecao dos agentes para atividades. Arquivos locais, indices MEMORY.md e documentos existentes de memoria sao preservados.
- Licoes aprendidas tem a familia lessons-learned, separada de memory. A sincronizacao do catalogo importa arquivos lessons-learned.md, *-lessons-learned.md e licoes-aprendidas.md em data/{slug}/out/ para catalog_files, com projeto e familia explicitos. Outros arquivos e projetos ficam fora desse recorte.
- A direcao e arquivo para banco. Importar uma licao nao reescreve o arquivo nem regenera indices de memoria. Uma remocao de orfao continua exigindo a acao administrativa explicita; nao apaga arquivos locais de licoes.
- O Administrador Global tem o seletor de projeto na tela /sync. A selecao se aplica ao estado, execucao e remocao de orfaos do catalogo e ao estado/execucao do ambiente, inclusive pelo canal SignalR.
- Os demais perfis, incluindo administrador de projeto, nao recebem o seletor. Usam o projeto ativo validado contra seus acessos; uma tentativa de selecionar outro projeto pela API e recusada antes de sincronizar.
- Cache, historico e resultados da tela ficam separados por projeto. Selecionar um projeto ou abrir a pagina nao dispara sincronizacao.

## Entrega

A migration M101_SyncLessonsWithoutMemories, versao 1.100.0, desativa a definicao memory e cria lessons-learned com ID CSUUID. Nao exclui memorias nem altera seu conteudo. Deve ser aplicada pelo procedimento de migrations do ambiente junto da publicacao do backend/frontend; nesta revisao foi exercitada apenas em MongoDB isolado de teste.

Testes cobrem permissao do seletor, escopo do status e do apply, tentativa de alterar projeto pela API, importacao de licoes de um unico projeto, preservacao de memorias e idempotencia da migration.

Validacao desta revisao: 6.113 testes backend aprovados na solucao completa; 221 testes frontend aprovados, mais dois testes novos do contrato SignalR. Os 11 testes relacionados a sincronizacao da suite Integration foram repetidos apos os ultimos ajustes dos endpoints. Build do frontend aprovado. A verificacao foi automatizada, sem executar sincronizacao contra o ambiente do usuario nem iniciar o harness.

Evidencias locais: logs/sync-project-solution-tests.log, logs/sync-project-frontend-tests.log, logs/sync-project-api-final-tests.log e logs/sync-project-ui-final-tests.log. O contrato Run(key) foi preservado para os clientes do projeto ativo; RunProject(key, projectId) atende a selecao explicita com a mesma autorizacao no servidor.
