# Operacao local da plataforma (Orchestrator)

Documento de operacao local da plataforma orquestradora (backend `PeopleBudget.Orchestrator.*`).
Conteudo movido das skills de workflow (RIC-97): informacoes de infraestrutura/seed local
NAO pertencem ao catalogo compartilhado de skills (`.ai/<slug>/skills/`), que e neutro
por projeto. Este doc e especifico da plataforma e do ambiente local do desenvolvedor.

## Executar workflow exige DOIS processos (RIC-119)

A API deixou de conduzir a execucao: ela apenas **enfileira**. Quem conduz e o
`PeopleBudget.Orchestrator.Worker`, em processo separado.

```bash
# terminal 1 - API (porta 6678)
dotnet run --project src/backend/PeopleBudget.Orchestrator.API

# terminal 2 - worker de execucao
dotnet run --project src/backend/PeopleBudget.Orchestrator.Worker
```

**Sem o worker no ar, nada executa** — a atividade fica visivelmente na fila e comeca a rodar
assim que ele sobe. Nao ha perda: a fila e o proprio documento no Mongo.

O worker precisa rodar na **mesma maquina** da API, por dois motivos:

1. a autenticacao das CLIs e por host — o login feito pelo Portal grava a credencial no store
   da maquina, e o worker precisa da mesma sessao;
2. o key ring do DataProtection tambem e por maquina — e ele que decifra os tokens de LLM
   guardados do usuario.

Ajustes em `ExecutionWorker` do appsettings: `MaxConcurrent` (default 2, porque cada execucao
spawna processo de CLI), `PollIntervalSeconds`, `HeartbeatSeconds` e `ClaimTimeoutSeconds`.

Execucao interrompida (worker derrubado) **nao volta sozinha**: e encerrada como interrompida e
a reexecucao e decisao de quem disparou — etapas ja aplicadas podem ter feito commit, push, PR
ou comentario no tracker.

## Senha admin (seed inicial)

Serve apenas para **bootstrap de ambiente novo** — dar a primeira entrada no Portal. Desde a
RIC-136 o tracking nao depende mais desse usuario: hooks e worker agem com a sessao de quem
esta logado.

Migration `M030_SeedAdminUser` cria/atualiza um usuario admin canonico:

- Email: `admin@hr-peoplebudget.local`
- Senha: lida da env var `INITIAL_ADMIN_PASSWORD`; se ausente, usa `ChangeMe!2026` e printa aviso para trocar.
- Hash: PBKDF2 + HMAC-SHA256 (100k iteracoes) via PasswordHasher do ASP.NET Identity.

Para resetar a senha do admin localmente:

```powershell
$env:INITIAL_ADMIN_PASSWORD = "NovaSenha!2026"
dotnet run --project src/backend/PeopleBudget.Orchestrator.Migrations
```

A migration e idempotente: se o user ja existe, atualiza so o hash; se nao existe, cria.

## API de tracking local

- A base URL da API de tracking (`{ApiBaseUrl}`) e emitida pelo hook `ensure_tracking_api`
  (ultima linha do STDOUT: `TRACKING_BASE_URL=...`) ou definida via env `PEOPLEBUDGET_BASE_URL`.
- Ambiente (local / hml / prod) via env `PEOPLEBUDGET_ENV`.
- Bearer JWT vem da **sessao do usuario logado no Portal** (RIC-136), gravada em
  `~/.peoplebudget/sessions/{userId}.env`. O hook nao autentica mais: `ma-hooks auth_status`
  apenas diagnostica qual sessao esta em uso e ate quando vale.
- Qual sessao: `PEOPLEBUDGET_SESSION_USER` (injetada pelo orquestrador ao spawnar a CLI) tem
  precedencia; em terminal aberto a mao, vale o ponteiro `sessions/current`, reescrito a cada
  login. Nunca se escolhe "o arquivo mais recente" — apos troca de conta isso agiria com a
  identidade errada.
- `PEOPLEBUDGET_USER` / `PEOPLEBUDGET_PASS` **nao existem mais**: guardar senha de conta em
  variavel de ambiente saiu junto com o login automatico do hook. Token expirado exige novo
  login no Portal.
