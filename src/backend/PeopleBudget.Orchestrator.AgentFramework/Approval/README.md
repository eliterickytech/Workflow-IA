# Gate de aprovacao por TOOL (RIC-88 T12) - CONGELADO

Estado em 01/09/2026: **implementacao completa, desligada por flag, nunca executada**.

Nao e codigo morto e nao deve ser apagado sem decisao explicita. Este README existe porque a
ausencia do `tool_approval_gate` nos arquivos de configuracao dos harnesses ja foi lida como
"hook orfao esquecido" - e nao e.

## Por que ele nao aparece em .claude/settings.json (nem codex, gemini, github)

O `tool_approval_gate` tem caminho de registro PROPRIO, em runtime. Quem faz a fiacao e o
`CliApprovalLaunch` (Infrastructure/Cli), no momento em que a CLI e lancada:

| CLI | Como o hook e wirado |
|---|---|
| Claude | `--settings <temp>.json` com `hooks.PreToolUse` |
| Gemini | escreve `.gemini/settings.json` se ausente, mais `--approval-mode=yolo` |
| Copilot | escreve `.github/copilot/settings.json` se ausente |

Registrar tambem nos arquivos versionados faria o hook rodar DUAS vezes por tool call. O teste
`HookInventoryTests.HookWiradoEmRuntimeNaoApareceNosArquivosVersionados` guarda isso.

## O interruptor

```
Approval:InjectToolGate   (ApprovalLaunchOptions)   default: false
```

Ausente do `appsettings.json`, entao vale `false`. O comentario no codigo declara o motivo:
nao alterar a invocacao da CLI sem validacao do operador, porque a fiacao e especifica de cada
CLI e alguns contratos estao em preview.

## O que existe e funciona

- `ApprovalsController` - `POST /internal/approvals/tool`, `POST /internal/approvals/{id}/decision`, `GET /internal/approvals`
- `ApprovalService` + `IApprovalWaiterRegistry` - coordena a espera pela decisao
- `MongoApprovalStore` - persiste em `approval_requests`, sobrevive a restart
- `ToolApprovalClient` (Hooks) - ponte HTTP, fail-closed em qualquer falha
- `CliApprovalLaunch` - injeta `PB_APPROVAL_TOKEN` e `PB_CLI_TOOL` no processo da CLI

## O que falta para ligar

1. **Politica.** `DefaultApprovalPolicy.Evaluate()` devolve `Ask` para TODA tool. Com isso, cada
   Read, Grep e Edit vira pedido de aprovacao com deadline de 120s - inutilizavel num workflow
   autonomo. Precisa de allow-list antes de qualquer teste real.
2. **Superficie de decisao.** Nenhuma tela consome `/internal/approvals`. A collection
   `approval_requests` esta vazia. Sem lugar para o humano decidir, todo pedido expira e nega.
3. **Validacao do operador** por CLI, que e o motivo declarado do opt-in estar desligado.

## Nao confundir com o gate de STEP

O que esta EM USO hoje e outro mecanismo, e ele funciona:

| | STEP (em uso) | TOOL (este diretorio) |
|---|---|---|
| Quem solicita | `MafStepExecutor`, quando `RequiresApproval` | hook `PreToolUse`, a cada tool call |
| Aggregate | `ExecutionGate` | `ApprovalRequest` |
| O que para | o grafo MAF (`WorkflowHalt`) | o processo da CLI |
| Tela | `ExecutionGatePanel` no portal | nenhuma |

Aprovar o resultado de um step (revisao apos desenvolvimento) e o caso de uso real. O gate por
tool seria complementar, para barrar ferramenta perigosa dentro de um step - nao substituto.
