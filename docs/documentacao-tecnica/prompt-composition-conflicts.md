# Correcao dos conflitos de prompts

## Comportamento

O agente executa o passo e devolve o resultado. Gates de aprovacao, escolha da proxima etapa e encerramento da execucao pertencem ao runtime. Instrucoes duraveis do papel nao devem mandar o agente iniciar outros passos, registrar outra execucao ou procurar ferramentas que nao foram disponibilizadas.

Guardrails globais preservam as secoes obrigatorias do contrato de saida e respeitam as secoes explicitamente condicionais. O relatorio de operacoes verifica a politica de branches recebida do projeto, sem impor master/develop/staging para todos os produtos. Formatos de implementacao e operacoes admitem bloqueio com evidencia; campos estruturados nao autorizam inventar PR ou teste realizado.

Na composicao, guardrails do projeto usam o projeto da execucao, inclusive para agentes compartilhados. Erro na leitura de instrucoes compartilhadas ou ausencia de globais ativos e preenchidos interrompe a composicao antes da busca e da chamada ao modelo. A configuracao legada sem repositorio compartilhado continua disponivel para os consumidores que nao usam essa dependencia.

Quando a forma realmente renderiza #papel, o compositor omite o resumo redundante SYSTEM PROMPT / You are / Description. Agentes legados sem papel renderizado preservam esse resumo. Quando a lista de projetos esta vazia e o projeto ativo foi resolvido, o slug do projeto preenche o contexto e os placeholders.

## Fontes versionadas

- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/agents.json`: dados duraveis dos papeis, handoff e criterios.
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/shared_instructions.json`: regras compartilhadas.
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/agent-templates/`: fontes embutidas dos 18 templates de agentes; o diretorio `.ai/` permanece projecao.
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/prompt_conflict_policy.json`: substituicoes conhecidas e orientacoes operacionais dos implementadores para a atualizacao dos cadastros existentes.
- `src/backend/PeopleBudget.Orchestrator.Migrations/Scripts/M078_PromptCompositionConflicts.cs`: migration 1.77.0, registrada no runner.

A migration corrige textos conhecidos em agents, shared_instructions, prompt_templates e catalog_files. Mantem campos e regras customizados fora dos blocos explicitamente atualizados. Instrucoes operacionais dos implementadores identificadas por categoria sao substituidas pela politica de capacidades reais. Atualiza versoes de agentes/templates alterados e insere templates compartilhados ausentes. A segunda aplicacao preserva documentos e timestamps.

O rollback automatico de textos nao e oferecido: a restauracao exige snapshot anterior do catalogo, para nao sobrescrever edicoes feitas depois da migration. A migration nao manipula execucoes nem reabre a DRHOPERACAO-919.

## Ativacao

Aplicar a migration com o runner oficial atualiza os textos na base. Os arquivos projetados recebem a nova versao pela Sincronizacao do Ambiente. As mudancas de codigo do compositor entram em vigor quando API/Worker forem reiniciados com o build atualizado; atualizar o banco nao substitui os assemblies dos processos que ja estao rodando.

## Validacao

Testes cobrem injecao do overlay correto em agente compartilhado, interrupcao quando guardrails nao podem ser carregados, ausencia de globais, identidade sem resumo duplicado, contratos condicionais e migration idempotente com preservacao de personalizacoes.

Validacao em 02/11/2026: suite completa com 5.791 testes aprovados e zero falhas. A migration 1.77.0 foi aplicada na base configurada `workflow-ai`; o status posterior confirmou a versao aplicada e nenhuma migration pendente. Os servicos em execucao nao foram reiniciados nesta entrega.

Evidencias fisicas em `data/hr-peoplebudget/out/DRHOPERACAO-919/evidencias/execucao-8c004075/`: `m078-aplicacao.log`, `m078-status.log` e `m078-validacao.json`. Os relatorios TRX originais estao identificados no JSON.

Comando da suite:

```powershell
dotnet test PeopleBudget.Orchestrator.sln --no-restore --nologo -v q -m:1 -p:PublishMaHooks=false -p:NuGetAudit=false
```

Antes de build, testes ou inicio dos servicos, parar as instancias existentes que possam bloquear assemblies. Usar as saidas padrao dos projetos; nao criar diretorios alternativos para contornar arquivos bloqueados. API, RAG e Worker executam a partir de seus projetos em `src/backend/`, com binarios em `bin/Debug/net9.0`. Ao iniciar, sempre parar a instancia anterior antes de subir a nova.

## Limites desta entrega

Esta correcao trata os conflitos identificados na revisao dos prompts. A selecao do repositorio pelo impacto aprovado, o isolamento dos artefatos da issue na busca e o preview do master completo sao entregas separadas do plano. Nao houve nova chamada de implementacao ao modelo para medir economia de tokens ou velocidade.

## Preambulo CLI cadastrado no Portal - M079

O prompt fixo foi removido de `ChatClientRouter.cs`. O roteador agora le o registro `_shared/templates/agents/runtime/cli-step-preamble.md` de `prompt_templates` por IPromptTemplateRepository, a cada chamada CLI. A rota API nao consulta esse template. A resolucao da rota tornou-se assincrona para usar a leitura do repositorio sem bloquear threads.

Edicao no Portal: **Orquestracao > Modelos de Prompt**, item **Contrato operacional do passo - CLI**, nome interno `_shared/templates/agents/runtime/cli-step-preamble.md`. O contrato inclui sete placeholders de chaves duplas: WorkflowName, StepOrder, AgentName, Activity, ActivityId, ExecutionId e WorkingDirectory. Substituicao ocorre somente sobre o texto do template; marcadores existentes no texto da atividade nao sao reinterpretados.

Template ausente, inativo, vazio, fora do projeto ou com placeholder desconhecido interrompe a chamada. Nao existe texto de fallback no roteador. Nome e versao usados sao registrados no log. Alteracoes no Portal sao lidas na chamada seguinte, depois que o runtime atualizado estiver em execucao.

A fonte inicial fica em `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/runtime-templates/cli-step-preamble.md`, embutida somente para cadastro pela M079, versao 1.78.0. O runtime nao le esse arquivo. A migration cria o registro quando ausente e preserva edicoes existentes, inclusive na reaplicacao.

A migration 1.78.0 foi aplicada em 02/11/2026 na base configurada `workflow-ai`; log em `data/hr-peoplebudget/out/DRHOPERACAO-919/evidencias/execucao-8c004075/m079-aplicacao.log`. A ativacao do novo roteador exige reiniciar API/Worker com o build atualizado. Esses processos nao foram reiniciados nesta alteracao.

Testes adicionais verificam recarga apos edicao no Portal, substituicao nao recursiva, rota API sem consulta, configuracoes invalidas e preservacao de edicoes na migration. O golden CLI foi atualizado somente no preambulo para refletir o novo texto do template.

Validacao final das duas correcoes: 5.799 testes aprovados, zero falhas. Evidencias em `m079-validacao.json`, na mesma pasta da atividade. Os servicos foram posteriormente reiniciados e verificados nos diretorios padrao dos projetos; as notas acima sobre ausencia de reinicio descrevem o momento de aplicacao das migrations.
