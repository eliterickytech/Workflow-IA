# Testes - PeopleBudget Orchestrator

Guia para rodar os testes e medir cobertura do orquestrador (backend .NET).

## Stack de teste

- **.NET 9** (`net9.0`)
- **xUnit** (runner)
- **NSubstitute** (mocks/stubs) - NAO usamos FluentAssertions; assercoes com `Assert.*`
- **coverlet.collector** (cobertura)
- **Mongo2Go** - sobe um `mongod` real e efemero para os testes que tocam o banco
- **ReportGenerator** - mescla os relatorios de cobertura em HTML/resumo

Config comum (framework, pacotes, `global using Xunit/NSubstitute`) fica em
[`tests/Directory.Build.props`](./Directory.Build.props). A config de cobertura
fica em [`coverlet.runsettings`](../coverlet.runsettings) na raiz.

## Projetos de teste

| Projeto | Tipo | Cobre |
|---|---|---|
| `PeopleBudget.Orchestrator.Domain.UnitTests` | unit | Dominio (aggregates, VOs, specs) |
| `PeopleBudget.Orchestrator.Application.UnitTests` | unit | Handlers CQRS, validators, mappings |
| `PeopleBudget.Orchestrator.AgentFramework.UnitTests` | unit | Runtime MAF, providers, MCP, tooling |
| `PeopleBudget.Orchestrator.Infrastructure.UnitTests` | unit + integracao Mongo | Repos (mongod real), Auth, RAG, Knowledge |
| `PeopleBudget.Orchestrator.IntegrationTests` | integracao full-stack | API via `WebApplicationFactory` + mongod real |
| `PeopleBudget.Orchestrator.TestCommon` | apoio | Builders/fixtures (NAO e projeto de teste) |

Solution: `PeopleBudget.Orchestrator.sln` (raiz).

> **Pre-requisitos:** SDK do .NET 9 (`dotnet --version` = 9.x). Os projetos
> `Infrastructure.UnitTests` e `IntegrationTests` sobem um `mongod` real via
> **Mongo2Go** - NAO e preciso MongoDB externo. Na **primeira** execucao o binario
> do mongod e baixado/extraido (pode levar ~1 min); execucoes seguintes sao rapidas.

> Todos os comandos abaixo assumem que voce esta na **raiz do repo**
> (`hr-workflow-ai/`).

---

## Rodar TODOS os testes

```bash
dotnet test PeopleBudget.Orchestrator.sln
```

Enxuto:

```bash
dotnet test PeopleBudget.Orchestrator.sln --nologo -v q
```

---

## Rodar um PROJETO de teste especifico

```bash
dotnet test tests/PeopleBudget.Orchestrator.Domain.UnitTests
dotnet test tests/PeopleBudget.Orchestrator.Application.UnitTests
dotnet test tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests
dotnet test tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests
dotnet test tests/PeopleBudget.Orchestrator.IntegrationTests
```

> Rodar so os projetos unit puros (Domain/Application/AgentFramework/CLI) e mais
> rapido porque nao sobe o mongod.

---

## Rodar testes INDIVIDUAIS (`--filter`)

O `--filter` casa contra `FullyQualifiedName`, `DisplayName`, `Name` e traits.
Combine com um projeto para ir mais rapido.

**Um metodo exato:**

```bash
dotnet test tests/PeopleBudget.Orchestrator.Domain.UnitTests \
  --filter "FullyQualifiedName=PeopleBudget.Orchestrator.Domain.UnitTests.Aggregates.AgentTests.Create_SetsDefaultsAndRaisesEvent"
```

**Todos os testes de uma classe:**

```bash
dotnet test --filter "FullyQualifiedName~AgentTests"
```

**Por substring do nome do teste** (`~` = contem):

```bash
dotnet test --filter "Name~Deactivate"
```

**Por namespace / area:**

```bash
dotnet test --filter "FullyQualifiedName~Aggregates.Workflow"
```

Operadores: `=`, `!=`, `~` (contem), `!~` (nao contem), combinados com `&` / `|`.

> Listar os nomes dos testes sem executar:
> ```bash
> dotnet test tests/PeopleBudget.Orchestrator.Domain.UnitTests --list-tests
> ```

### Testes pulados (Skip)

Alguns testes de integracao estao `[Fact(Skip="ACHADO(fonte): ...")]` porque
**expuseram bugs reais** no codigo de producao (ex.: `AiModelIdSerializer` que nao
trata null, filtros de enum int-vs-string, upsert que altera `_id`). O motivo fica
no proprio atributo `Skip`. Ver a secao de achados no relatorio de cobertura.

---

## Cobertura de codigo (coverage)

O `coverlet.runsettings` (raiz) ja define o coletor + as exclusoes acordadas
(glue de bootstrap/DI/migrations + adapters de I/O externo que exigem infra ao vivo).

### Caminho rapido: subcomando C#

O jeito recomendado e o subcomando `coverage` do ma-hooks (ex-`coverage.ps1`, migrado
p/ C# porque o repo hr-workflow-ai e 100% C#), que roda os testes com cobertura, mescla
tudo com o ReportGenerator e imprime o resumo:

```bash
dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- coverage                 # toda a solution + relatorio
dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- coverage --unit-only     # so os projetos unit (sem mongod)
dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- coverage --project Domain # so um projeto
dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- coverage --open           # abre o HTML ao final
```

Flags extras: `--no-report` (so coleta) e `--report-only` (so mescla o ja coletado).

Saida em `storage/coverage/` (gitignored): cobertura por projeto e o relatorio
mesclado em `storage/coverage/report/index.html` (+ `Summary.txt`).

### Caminho manual

1. Coletar (o coletor vem do `coverlet.runsettings`; nao precisa de `--collect`):

```bash
dotnet test PeopleBudget.Orchestrator.sln \
  --settings coverlet.runsettings \
  --results-directory storage/coverage/all
```

2. Mesclar em HTML (instale a tool uma vez):

```bash
dotnet tool install --global dotnet-reportgenerator-globaltool

reportgenerator \
  "-reports:storage/coverage/all/**/coverage.cobertura.xml" \
  "-targetdir:storage/coverage/report" \
  "-reporttypes:Html;TextSummary"
```

Abra `storage/coverage/report/index.html`. O global fica em `Summary.txt`.

### Dois numeros de cobertura

- **Superficie testavel** (default do `coverlet.runsettings`): exclui os adapters
  de I/O externo (SDK OpenAI/Azure, processo/PTY, git, `$vectorSearch` do Atlas,
  SignalR) que nao sao unit-testaveis. E a meta de **>=90%**.
- **Cru** (tudo): para ver o numero sem as exclusoes de adapters, gere o relatorio
  sem `--settings` ou remova o bloco `<Exclude>` de adapters do runsettings.

---

## Dicas

- `dotnet test --nologo -v q` reduz o ruido de build.
- `dotnet build` antes separa erros de compilacao de falhas de teste.
- `--blame-hang-timeout 120s` ajuda com testes travados (util nos de integracao).
- Se um `dotnet test` de integracao for interrompido no meio, um host da API pode
  ficar orfao segurando DLLs; encerre o processo `PeopleBudget.Orchestrator.API`
  antes de rebuildar.
