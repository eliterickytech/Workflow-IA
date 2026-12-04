# Persistencia das revisoes MongoDB

As colecoes `mongo_reviews`, `mongo_read_captures` e `mongo_review_runs`
seguem o padrao BSON do orquestrador: campos camelCase, datas BSON e
identificadores UUID binarios legados de C# (CSUUID, subtipo 3).

`MongoReviewStore` usa os serializers registrados pelo projeto. O identificador
do usuario, representado por string no contrato de aplicacao, tambem e gravado
como CSUUID. Os identificadores opcionais permanecem nulos quando ausentes.
Os campos completos ficam no documento, incluindo consultas e medicoes;
nao ha mais um `payload` JSON contendo o registro inteiro.

## Migration 1.89.0

`M090_MongoReviewBsonIds` converte o formato anterior sem trocar os valores
logicos dos UUIDs. Inclui as referencias de projeto, atividade, execucao,
usuario, chamada do especialista e capturas anteriores/posteriores.

Antes da escrita, verifica todos os documentos e identifica colisao de IDs
ou divergencia entre as referencias do payload e os campos indexados.
Cria um backup Extended JSON conferido em `data/backups/mongo-review-csuuid-*`.
Como `_id` e imutavel, insere a representacao binaria antes de remover o
registro com chave textual. A remocao exige que o original continue igual
ao documento lido. Uma interrupcao pode ser retomada; conteudos divergentes
nao sao sobrescritos. Os indices atuais continuam usando os mesmos campos.

Aplicacao coordenada:

1. Parar as instancias de API e Worker que acessam a base em questao. A versao
   antiga usa IDs textuais e payload JSON e nao e compativel com o novo formato.
2. A partir da raiz do repositorio, executar apenas a versao preparada:

   ```powershell
   dotnet src/backend/PeopleBudget.Orchestrator.Migrations/bin/Debug/net9.0/PeopleBudget.Orchestrator.Migrations.dll up 1.89.0
   ```

3. Conferir a verificacao final das tres colecoes e o registro em `_migrations`.
4. Iniciar API e Worker atualizados nos caminhos normais do projeto.

Se houver erro, manter os escritores parados e conferir o backup antes de
retomar. `DownAsync` nao faz reversao automatica: uma restauracao exige o
backup e a mesma coordenacao das instancias.

## Validacao

- 1.680 testes da infraestrutura aprovados, incluindo testes com MongoDB isolado.
- Gravar/ler as tres colecoes, filtros de escopo e substituicoes existentes.
- Converter dados legados, preservar referencias e medicoes e repetir a migration.
- Rejeitar colisao de conteudos antes de qualquer escrita e preservar o sentido
  de UUIDs originalmente gravados no formato Standard.
- Migration 1.89.0 aplicada a `workflow-ai` em 04/11/2026, com 49 documentos
  convertidos e verificados: 23 em `mongo_reviews`, 7 em `mongo_read_captures`
  e 19 em `mongo_review_runs`.
- Backup conferido em `data/backups/mongo-review-csuuid-20261104T0646041208660Z/`.
- API e Worker locais parados antes da alteracao, compilados e reiniciados nos
  diretorios habituais `src/backend/*/bin/Debug/net9.0/`. Os dois carregam a
  mesma versao compilada de Infrastructure, conferida por SHA-256.
- O Portal voltou a consultar `/api/mongo-reviews/dashboard` com HTTP 200,
  conforme o log da API, confirmando a leitura do formato nativo em execucao.
- Logs deste reinicio: `logs/service-api-csuuid-1.89.0.stdout.log` e
  `logs/service-worker-csuuid-1.89.0.stdout.log`.

A correcao de representacao dos identificadores nao recria execucoes ausentes.
O erro de revisao vinculada a execucao inexistente deve ser tratado separadamente.
