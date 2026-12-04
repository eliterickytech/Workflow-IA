# Reindexacao do conhecimento

Executar da raiz do repositorio. Usa a configuracao de banco da API, os repositorios existentes e a conexao de embeddings do usuario cadastrada no Portal. Nao inicia o harness nem chama a API do Orchestrator.

Inventario de fontes, chunks e estado dos indices:

```powershell
dotnet run --project src/scripts-utils/reindex-knowledge
```

Reindexacao completa das fontes cadastradas em rag_folder_sources:

```powershell
dotnet run --project src/scripts-utils/reindex-knowledge -- --apply --force --project hr-peoplebudget --user <email-ou-id>
```

Sem --force, processa somente arquivos novos, alterados ou incompletos. O usuario pode ser identificado pelo nome do perfil local quando existir um unico email correspondente. A validacao inicial exige um vetor completo em ate 45 segundos. Cada lote tem limite de 60 segundos e a versao anterior do documento permanece disponivel se a geracao falhar.

Consulta real, com filtro de projeto e indicacao do caminho de recuperacao:

```powershell
dotnet run --project src/scripts-utils/reindex-knowledge -- --user <email-ou-id> --project hr-peoplebudget --query "cancelamento de lote contabil"
```

O modo rankFusion ou client-rank-fusion identifica a fusao entre BM25 e vetores. Os modos de degradacao sao explicitados; filesystem nao equivale a busca hibrida. Aumentar a quantidade de chunks nao comprova melhoria de qualidade: validar consultas representativas e fontes recuperadas.

Documentos usam embeddings de 1024 dimensoes. Codigo continua sendo consultado diretamente na branch pelo RepositoryContextProvider; este utilitario nao cria embeddings do codigo.

Publicacao de uma extracao nova das duas raizes TDN, com dump adjacente `<pasta>-trace.json`:

```powershell
dotnet run --project src/scripts-utils/reindex-knowledge -- --publish-tdn data/hr-peoplebudget/out/RIC-282/tdn-refresh --project hr-peoplebudget
dotnet run --project src/scripts-utils/reindex-knowledge -- --apply --project hr-peoplebudget
dotnet run --project src/scripts-utils/reindex-knowledge -- --retire-tdn --project hr-peoplebudget
```

As operacoes sao sequenciais. Espere cada processo terminar antes de compilar ou executar a proxima: o Windows mantem DLLs do utilitario bloqueadas durante a indexacao.

A publicacao exige ids unicos, as duas raizes, contagem igual ao dump e todas as imagens locais. Atualiza `catalog_files`, preserva uma copia dos textos anteriores e prepara um cache versionado em `storage/knowledge/{slug}/tdn`. Imagens permanecem no disco; nao sao binarios no catalogo. O cache precisa estar disponivel na maquina que atualiza os indices. Projecoes `.ai` nao sao escritas pelo utilitario.

A retirada valida arquivo por arquivo: hash atual, quantidade de chunks, indices unicos e vetores completos. Somente depois remove os chunks TDN antigos da projecao `.ai`, preservando os textos sem embedding em um arquivo de diagnostico. A extracao original e os cadastros antigos permanecem disponiveis para investigacao. O comando nao remove arquivos locais.
