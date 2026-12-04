# DRHOPERACAO-1183 - Extracao Datadog no Portal

## Acesso

Em Scripts de Banco, categoria Datadog, procure:

- Nome: Acessos ao TRHO por tela - Datadog RUM.
- Chave: datadog.relatorio-acessos-trho.
- Ambiente: PROD.
- Tenant: TOTVS, identificador RUM zf0y84vo717g8hjx, confirmado pelo operador.
- Parametros: From e To, datas ISO 8601 com fuso horario.

O botao Executar abre o formulario e a secao Execucoes. O CSV existente da
DRHOPERACAO-1183 foi vinculado nessa secao com origem Importado da atividade.
Use Baixar para obter o arquivo. Nao e necessario preencher datas para baixar
uma entrega ja existente; as datas sao exigidas somente para uma nova extracao.

## Conexao e credenciais

O Portal usa o servidor MCP datadog cadastrado no multiagente e o pipeline IMCPClient.
O usuario e o projeto sao passados explicitamente ao executor em background.
IMcpCredentialResolver consulta o token pessoal cadastrado no banco; o token nao
entra nos parametros do script, arquivos CSV, localStorage ou variaveis de ambiente.
O transporte e HTTP MCP, com as tools search_datadog_rum_events e aggregate_rum_events.
Nao ha chamada REST direta ao Datadog nem execucao do JavaScript legado do navegador.

A extracao nao abre ambiente ou tenant MongoDB. O campo de tenant nao e solicitado
no formulario: tenantId e tenantName sao fixados no cadastro do script no banco.
O Portal mostra MCP Datadog - Tenant TOTVS. Contagem e todas as paginas usam
(@type:view service:rh-people-budget-ui env:prod) @usr.tenantId:"zf0y84vo717g8hjx".
Eventos de outros tenants ou sem tenant identificado ficam fora do CSV. Um usuario
sem nome ou email pode ser incluido se o evento estiver vinculado ao tenant TOTVS.

As tools e os argumentos foram conferidos em handshake real com o token pessoal
do banco, incluindo cursor, detailed_output e telemetry. A documentacao oficial
esta em https://docs.datadoghq.com/mcp_server/tools/.

## Resultado e integridade

O CSV mantem as colunas data_hora_brt, usuario, email, tenant_id, tela, url_path,
tempo_na_tela_s e sessao_id. Usa ponto e virgula, UTF-8 com BOM e horario de Brasilia.
O executor percorre os cursores, elimina views repetidas e compara o total com a
contagem retornada pelo MCP. Cursor repetido, lote truncado ou contagem divergente
resultam em falha; o arquivo parcial nao e publicado como resultado final.

O MCP retorna envelopes METADATA, JSON_DATA e TSV_DATA. Esses marcadores delimitam
texto, nao XML: rum_explorer_url pode conter separadores & sem escape. O leitor
extrai somente os campos conhecidos de metadados e os blocos de dados, sem parser
XML ou resolucao de entidades externas. Instrucoes no texto da resposta sao
ignoradas. Respostas JSON estruturadas e JSON por linha tambem sao aceitas.

## Cadastro e entrega existente

A migration M093, versao 1.92.0, registra o script ativo em db_scripts, com snapshot
em db_script_versions e ids CSUUID. Atualiza as orientacoes das skills no banco,
preserva cadastros personalizados e nao altera tokens. O seed reutilizavel fica em
Seed/extraction-defs/relatorio-acessos-trho.json no projeto de migrations.

O arquivo preexistente
data/hr-peoplebudget/out/DRHOPERACAO-1183/acessos-trho-views-2026-10-05_a_2026-11-03.csv
foi vinculado por referencia, sem copia e sem nova consulta Datadog. O cabecalho e
os registros foram lidos com parser CSV: 36.906 linhas de dados. O registro tem
origin=activity-artifact e issue=DRHOPERACAO-1183, identificando a importacao sem
atribuir a entrega antiga ao novo executor MCP.

O importador foi reaplicado para verificar idempotencia: permaneceu somente um
registro vinculado ao arquivo. Nenhuma nova execucao da atividade foi criada.

## Validacao local em 04/11/2026

- 63 testes de infraestrutura aprovados: scripts MongoDB existentes, extracao RUM,
  credenciais MCP, paginacao, duplicacao, arquivo incompleto e migration.
- 7 testes do Portal aprovados: execucao sem tenant MongoDB e download da entrega importada.
- Builds do frontend, API e Worker aprovados.
- Migration 1.92.0 aplicada na base workflow-ai; script ativo e arquivo conferidos no banco.
- API e Worker atualizados dos diretorios normais do checkout, com os mesmos binarios.
- Conexao MCP real e respostas vazias de validacao conferidas; nao foi gerado outro
  relatorio de dados de producao nem feita uma nova extracao da atividade.
- A validacao do formulario e automatizada; nao houve conferencia visual no navegador.

Evidencias operacionais: logs/datadog-rum-mcp-schema.json, logs/datadog-catalog-final.json
e logs/service-api-datadog-1.92.stdout.log e logs/service-worker-datadog-1.92.stdout.log.

## Correcao do leitor MCP em 04/11/2026

As tentativas 0917523c-299e-4bfa-bed6-751c6c201a9b e
d4f71112-df8d-43be-a93d-40f0fda2ee89 falharam antes da leitura dos eventos:
o leitor tratava o envelope METADATA como XML, mas rum_explorer_url contem &
sem escape. A autenticacao pessoal MCP ja havia passado pela verificacao inicial.
A leitura seletiva dos metadados remove essa dependencia de XML.

A verificacao real tambem confirmou que count e o total da consulta, nao o total
da pagina: uma resposta apresentou count=6640 e somente um evento, respeitando
limit=1. O leitor aceita esse contrato; o exportador continua conferindo o total
final do CSV contra a agregacao, alem de rejeitar cursores repetidos e arquivos
incompletos. Metadados invalidos produzem uma mensagem descritiva no Portal.

- 58 testes de scripts aprovados, incluindo os dois formatos reais e geracao de CSV.
- Consulta MCP real com token pessoal do banco: contagem, um evento com cursor e
  conversao pelas mesmas colunas do exportador. Nenhum dado pessoal foi registrado
  nos logs de validacao.
- Builds da API e do Worker aprovados; servicos atualizados no checkout principal.
- As duas tentativas anteriores permanecem no historico; nenhuma atividade foi
  reaberta e nenhuma extracao completa foi repetida automaticamente.

Evidencias: logs/datadog-xml-fix-tests.log, logs/datadog-parser-live-validation.log,
logs/datadog-xml-fix-api-build.log e logs/datadog-xml-fix-worker-build.log.

## Continuacao paginada sem count

A tentativa seguinte interrompeu depois de 68 linhas porque o MCP omite count em
algumas respostas de continuacao. Esse total e opcional na leitura das paginas;
a referencia continua sendo a agregacao inicial da extracao. Quando presente,
displayed_items e comparado ao numero de eventos realmente fornecidos na pagina.
Uma resposta truncada exige has_more=true e um cursor para continuar.

A verificacao MCP real percorreu tres paginas com 64, 67 e 57 eventos. A terceira
nao trouxe count e foi lida corretamente. Uma consulta restrita a uma view confirmou
a pagina final: um evento, has_more=false e nenhum cursor. Foram aprovados 66 testes
de scripts, incluindo a geracao de CSV com continuacao sem count. Nao foram
registrados dados pessoais nos logs nem criada uma execucao de atividade para essa
verificacao.

Evidencias: logs/datadog-pagination-validation.log e logs/datadog-pagination-fix-tests.log.

## Restricao ao tenant TOTVS

O operador confirmou o tenant RUM zf0y84vo717g8hjx. A migration M094 (1.93.0),
aplicada na base workflow-ai, grava tenantId e tenantName na definicao do script.
O cadastro existente passou para a versao 2, com snapshot, preservando as execucoes
e os arquivos anteriores. As skills do banco e o seed tambem recebem a orientacao.

O executor agrupa a query original antes de acrescentar o filtro obrigatorio de
tenant. Contagem e cada pagina recebem a mesma query; um evento sem o tenant
esperado impede a publicacao do arquivo parcial. Nenhuma credencial mudou.

Validacao: 70 testes de scripts e 8 testes do Portal aprovados, builds do frontend,
API e Worker aprovados. Uma extracao real de amostra, com janela de um segundo,
usou IDatadogRumClient pelo pipeline IMCPClient e o token pessoal do banco. O CSV
teve uma linha, com tenant_id=zf0y84vo717g8hjx; a contagem conferiu. O CSV temporario
foi removido e nao foi criado registro de execucao de atividade ou de script.
API e Worker foram atualizados dos diretorios normais do checkout.

Evidencias: logs/datadog-totvs-final-tests.log, logs/datadog-totvs-frontend-tests.log,
logs/datadog-totvs-migration.log e logs/datadog-totvs-export-validation.log.

## Periodo fixado e conferencia final

A execucao 712b6b97-c855-4b8e-ae20-dc8e1de8ace7 comecou em 04/11/2026 as
18:16:47 e terminou as 18:24:59 (Brasilia). O fim pedido era 23:59:59 UTC, isto e,
20:59:59 de Brasilia. Portanto a janela ainda recebia novos acessos durante a
leitura. O erro registrou 29.071 views unicas contra 29.002 da contagem inicial.
Esse periodo aberto explica a possibilidade de crescimento entre as consultas;
o historico nao preserva os eventos para atribuir individualmente as 69 views.

O pedido agora fixa readWindow.from e readWindow.to em BSON Date no banco. O fim
efetivo e o menor entre o fim solicitado e createdAt. Os parametros originais sao
preservados. Execucoes antigas ainda em fila recebem o mesmo limite antes de chamar
o MCP; nao ha migracao nem reescrita de execucoes encerradas.

Contagem e todas as paginas usam o mesmo periodo absoluto. Ao terminar os cursores,
uma nova contagem confere as linhas realmente gravadas: variacao de indexacao desde
a contagem inicial nao causa falha se a contagem final confirmar o CSV. Divergencia
final, cursor invalido ou tenant diferente continuam impedindo a publicacao parcial.
O Portal mostra o periodo efetivamente consultado, em horario de Brasilia.

O progresso final tambem grava todas as linhas processadas em caso de erro ou
cancelamento, mesmo quando a ultima atualizacao percentual ja estava em 99%.

Validacao: 75 testes de scripts e 9 testes do Portal aprovados; build do frontend
aprovado. Os casos cobrem periodo futuro fixado no pedido, preservacao de periodo
passado e dos parametros, continuacao antiga em fila, indexacao entre as contagens,
falha com progresso exato e ausencia de arquivo final quando a conferencia diverge.
A extracao mensal anterior nao foi reexecutada automaticamente.

Evidencias: logs/datadog-fixed-window-tests.log,
logs/datadog-fixed-window-frontend-tests.log e logs/datadog-fixed-window-frontend-build.log.
