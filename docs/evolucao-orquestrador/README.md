# Plano de evolução do Workflow-IA

**Decisão proposta:** manter o Microsoft Agent Framework (MAF), reduzir a superfície de implantação e tornar o fluxo principal fácil de descobrir. Só introduzir um motor durável se a retomada e a execução remota justificarem o custo operacional. [Comparativo e critérios multicloud](./decisao-multicloud.md).

Escopo desta branch: documentação, sem implementação, troca de framework, deploy ou execução de testes. A revisão estática usa `645d21c69c31` da `develop`.

## Diagnóstico

- O [executor MAF](https://github.com/eliterickytech/Workflow-IA/blob/645d21c69c317a19378205af880120fc4ea78e8e/src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Maf/MafWorkflowExecutor.cs) traduz o domínio para um grafo e roda em processo; o agregado Mongo é a fonte de verdade do portal e das retomadas por aprovação.
- O [worker](https://github.com/eliterickytech/Workflow-IA/blob/645d21c69c317a19378205af880120fc4ea78e8e/src/backend/PeopleBudget.Orchestrator.Worker/ExecutionWorker.cs) reivindica execuções, renova a posse e observa cancelamentos. Ao expirar a posse, ele encerra a execução como interrompida: reexecutar cegamente pode duplicar efeitos externos.
- O [notificador](https://github.com/eliterickytech/Workflow-IA/blob/645d21c69c317a19378205af880120fc4ea78e8e/src/backend/PeopleBudget.Orchestrator.API/Realtime/ExecutionChangeStreamNotifier.cs) envia alterações de estado pelo SignalR a partir do Mongo, com polling quando não há change stream. Já o [cliente CLI](https://github.com/eliterickytech/Workflow-IA/blob/645d21c69c317a19378205af880120fc4ea78e8e/src/backend/PeopleBudget.Orchestrator.AgentFramework/Providers/Cli/CliChatClient.cs) aguarda a resposta completa mesmo no método de streaming. Log ou progresso de uma etapa não equivale a streaming de texto do modelo.
- O [projeto do worker](https://github.com/eliterickytech/Workflow-IA/blob/645d21c69c317a19378205af880120fc4ea78e8e/src/backend/PeopleBudget.Orchestrator.Worker/PeopleBudget.Orchestrator.Worker.csproj) usa `net9.0`, fora de suporte desde 09/11/2026. [Ciclo oficial do .NET](https://learn.microsoft.com/lifecycle/products/microsoft-net-and-net-core).

## Ordem de execução

As metas abaixo são critérios pro piloto, não números já medidos. Primeiro medir o fluxo atual para estabelecer uma linha de base.

| Ordem | Entrega | Implementação proposta | Aceite |
| --- | --- | --- | --- |
| P0 | Atualizar runtime | Migrar backend e testes para .NET 10 LTS; alinhar SDK, CI, containers e wrappers de inicialização. Validar compatibilidade de MAF, Mongo e SignalR sem alterar o fluxo. | Build e testes existentes no CI; automação de smoke cobre início, aprovação, cancelamento e conclusão sintéticos. Rollback validado no ambiente de teste. |
| P1 | Portal simples | Navegação principal: **Atividades**, **Execuções** e **Configurações**. Abrir diretamente em uma lista com “Nova atividade” e “Retomar”. Catálogos, integrações, diagnósticos e RAG ficam no modo avançado conforme perfil. Aprovações aparecem no contexto do passo. Não mudar permissões ao reorganizar menus. | Em piloto, ao menos 4 de 5 novos usuários iniciam e aprovam o primeiro fluxo sem ajuda; comparar tempo, abandono e pedidos de suporte com a linha de base. |
| P1 | Instalação previsível | Um comando de bootstrap com perfil **Essencial** (portal, API, worker e persistência), deixando RAG e integrações extras como opt-in onde o workflow permitir. Mostrar preflight, prontidão e ação corretiva. Avaliar servir o frontend compilado pelo host da API para diminuir processos distribuídos; manter o worker isolado. | Instalação limpa em duas máquinas sem ajustar caminhos à mão; perfil essencial executa workflow sintético. Preservar instalador anterior enquanto o piloto roda. Checar modo degradado e bloqueio de ações com efeito externo se os controles obrigatórios não estiverem operantes. |
| P2 | Execução visível | Separar linha do tempo durável (fila, passo, aprovação, falha, conclusão) de saída parcial opcional. Versionar eventos com `executionId`, `stepId`, `attempt` e sequência; deduplicar na UI, reconciliar snapshot ao reconectar e redigir segredos antes de persistir ou emitir saída. Só habilitar deltas em CLIs que exponham saída incremental confiável; demais mostram apenas status e resultado final. | Desconectar/reconectar sem perder o estado final; executar com Mongo sem change stream; emitir “passo iniciado” antes da resposta do modelo; provar saída incremental quando suportada e sem degradação de cancelamento. |
| P2 | Retomada segura | Distinguir pausas humanas, falhas transitórias, interrupções com efeito desconhecido e cancelamento explícito. Validar uma chave estável por efeito lógico (execução + passo + operação), persistir intenção e recibo, conferir o estado remoto antes de repetir. Não atrelar a chave à tentativa. Timeouts e retries com limite só para operações classificadas. Se não der para provar o efeito, parar para reconciliação. | Em sandbox, matar o worker antes e depois de um efeito simulado, antes de gravar o recibo, e retomar sem duplicar. Repetir com aprovações duplicadas, concorrência, cancelamento e falta de conexão. Verificar efeito único no sistema externo, não só o status no Mongo. |
| P3 | Piloto remoto e decisão | Extrair um contrato pequeno entre controle, executor MAF e runners por ambiente. Testar o mesmo cenário com worker atual e um backend candidato; não construir três adaptadores em paralelo. | Aprovação sobrevive a reinício, cada execução tem um único dono, versão antiga continua utilizável durante rollout, e o segundo ambiente roda o mesmo cenário sem reescrever regra de negócio. |

## Backlog de manutenção

- **Por PR:** build, testes de contrato de eventos e adapters, um smoke com CLI simulada, verificação de dependências, sem uso de credenciais ou sistemas corporativos.
- **A cada release:** smoke de upgrade e rollback, compatibilidade dos artefatos e do esquema, verificação de retomada de execuções em curso; rollback bloqueado se incompatível com a persistência já migrada.
- **Rotina operacional:** medir tempo até a primeira etapa visível, profundidade/idade da fila, execuções órfãs, tempo em aprovação, falhas por CLI e taxa de retomada. Atribuir dono, limites e resposta para cada alerta antes de expandir.
- **Onboarding:** manter guia único do perfil Essencial, diagnóstico curto com next steps e um workflow de demonstração sem dados reais. Publicar módulos avançados só se forem úteis e registrar quais ainda podem ser consolidados.

## Primeiro recorte

1. Definir o workflow sintético que servirá de teste do começo ao fim.
2. Abrir a atualização do runtime como mudança independente.
3. Pilotar uma tela de execução simples, com linha do tempo e aprovação contextual, preservando o portal atual por configuração.
4. Só depois medir se o maior gargalo remanescente é operação multicloud, retomada ou execução da CLI.
