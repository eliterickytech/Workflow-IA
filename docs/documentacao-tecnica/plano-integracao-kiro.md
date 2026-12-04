# Plano de integracao do Kiro ao multiagentes

Data: 2026-11-07.
Estado: contexto nativo, vinculo duravel, inicio idempotente, cursor de progresso e telemetria Kiro implementados na branch `ricardo-perdigao-kiro`. Migration anterior aplicada; os servicos em execucao ainda nao receberam estas ultimas mudancas. Em 2026-11-07 o operador confirmou que nao ha maquina remota definida. Publicacao atualizada dos hooks, atualizacao dos executores, sincronizacao e pilotos continuam pendentes. Checklists distinguem implementacao, dependencia e homologacao.

## Acompanhamento das etapas

Atualizado em 2026-11-07. Sao **43 de 66 tarefas das etapas concluidas**, com **23 abertas**. Foram separados dois trabalhos de homologacao/configuracao das implementacoes da etapa 5. Esta contagem nao inclui os criterios de aceite finais nem significa que o Portal ja esteja homologado.

| Etapa | Checklist | Concluido | O que falta |
| --- | --- | --- | --- |
| [0 - Compatibilidade](#etapa-0---prova-de-compatibilidade-antes-de-alterar-a-arquitetura) | 5/11 | CLI 3.1.0, eventos V3, ferramentas em fixture e retomada nativa. | Auth exclusiva pela chave, gateway real, interrupcao em curso e provas remotas. API aguarda endpoint. |
| [1 - Catalogo e identidade](#etapa-1---catalogo-identidade-e-prontidao) | 6/7 | Catalogo, modelo/motor, roteamento, credencial efemera e prontidao independente por canal. | Validacao no host remoto ainda nao definido. |
| [2 - Executor e eventos](#etapa-2---executor-e-eventos) | 5/6 | stdin, resultado terminal, ferramentas/turnos, encerramento do processo e creditos separados. | Matriz de UTF-8, caminhos com espacos, prompts longos e stderr. Piloto de cancelamento ainda pendente. |
| [2B - Servico remoto](#etapa-2b---apiservico-remoto-e-distribuicao-da-execucao) | 5/12 | Backend, inicio idempotente, journal duravel, consulta apos timeout, contrato de dados e cursor de progresso. | Homologacao no executor remoto; API direta ainda sem contrato. |
| [3 - Contexto e controles](#etapa-3---contexto-ferramentas-e-controles) | 8/10 | AGENTS/steering/skills explicitos, anexos atuais, permissoes por ferramenta e retomada com atualizacao de contexto; provas na CLI 3.1.0. | Gateway real, hooks publicados e isolamento completo comprovados no piloto do Portal. |
| [4 - Retomada e aprovacoes](#etapa-4---retomada-e-aprovacoes-humanas) | 4/7 | Vinculo duravel com canal/host/conta/usuario/projeto/repositorio; retomada real em outro processo do adaptador. | Provas dos gates humanos, subconjunto de CAs e PR em rascunho. |
| [5 - Portal e sincronizacao](#etapa-5---portal-sincronizacao-e-entrega-gradual) | 10/13 | Configuracao pessoal, canais distintos, creditos/modelo/motor/sessao no progresso persistido, migration e renderizadores. | Configurar/homologar remoto quando houver host, validar tela ao vivo, atualizar hooks/servicos e sincronizar. |

Leitura dos checklists:

- `[x]`: tarefa descrita concluida com a evidencia indicada. Uma tarefa de codigo concluida nao comprova a homologacao da etapa inteira.
- `[ ] IMPLEMENTACAO`: ainda falta desenvolvimento.
- `[ ] VALIDACAO`: ainda falta executar a prova descrita; nao significa que o codigo esteja ausente.
- `[ ] DEPENDENCIA`: depende de endpoint, ambiente ou informacao ainda indisponivel.
- `[ ] OPCIONAL`: alternativa fora do primeiro adaptador CLI.

Cada etapa abaixo mantem seu checklist detalhado, aponta a evidencia existente e explicita o proximo trabalho. Os 12 criterios de aceite finais continuam abertos ate as respectivas provas de ponta a ponta.

## Objetivo e escopo confirmado

Disponibilizar Kiro como provedor de execucao dos agentes do Portal, preservando identidade do usuario, repositorio da atividade, checklists, evidencias e aprovacoes humanas.

Escopo confirmado pelo operador: CLI local e API/servico remoto. Planejar os dois canais com o mesmo contrato de atividade, identidade, evidencias e aprovacoes, preservando as diferencas de transporte e ambiente.

Uma chave para autenticar a CLI nao comprova a existencia de uma API de inferencia compativel com OpenAI. IDE, CLI, ACP, Worker remoto e cloud gerenciada precisam ser tratados como superficies distintas.

O Portal continua sendo o dono da atividade e dos handoffs. Recursos internos do Kiro, como workflows, specs ou subagentes, nao substituem as etapas e os gates humanos cadastrados no multiagentes.

## Arquitetura proposta para os dois canais

| Canal | Caminho de execucao proposto | Validacao necessaria |
| --- | --- | --- |
| Local | Portal -> contrato de execucao -> Worker local -> adaptador Kiro CLI. | Binario, credencial, repositorio e ferramentas no host do usuario. |
| Servico remoto do multiagentes | Portal -> API/fila existente -> Worker remoto autorizado -> adaptador Kiro CLI. | Posse exclusiva do job, checkout remoto, isolamento por usuario/projeto e alcance do gateway. |
| API oficial do Kiro | Adaptador remoto dedicado, caso um contrato oficial esteja disponivel e homologado. | Endpoint, autenticacao, eventos, ferramentas, retomada e cancelamento documentados e exercitados. |
| Cloud gerenciada pelo Kiro | Adaptador da CLI usando sessao cloud. E uma alternativa de execucao remota, nao uma API de inferencia comprovada. | Repositorios suportados, identidade, rede, entrega e controles do Portal. |

Proposta inicial para o canal remoto: reaproveitar o Worker e a fila existentes, evitando criar um servico separado antes de comprovar necessidade. Se a API oficial atender ao contrato, implementar seu transporte como adaptador, sem forcar passagem pelo cliente OpenAI atual.

A documentacao consultada confirma cloud por CLI; a pesquisa ainda nao estabeleceu um contrato publico de API de inferencia do Kiro. Os prerequisitos cloud citam GitHub/GitLab. Para os repositorios Azure DevOps deste projeto, validar suporte ou mecanismo autorizado de entrega antes de escolher esse caminho; nao criar espelhamento automaticamente.

Fontes: [cloud sessions](https://kiro.dev/docs/cloud-sessions/), [headless com cloud](https://kiro.dev/docs/cli/headless/).

Decisoes compartilhadas dos canais:

- Provedor, modelo, motor, canal e alvo de execucao sao campos distintos. Selecionar API/servico remoto nao significa selecionar uma CLI local com outro nome.
- Persistir o canal solicitado e o efetivo. Nao trocar automaticamente de canal, provedor ou maquina depois de timeout ou falha.
- Reutilizar os drivers Worker/LocalWorker quando compativeis; criar outro driver somente se a prova mostrar um ciclo de vida diferente.
- Uma atividade possui identidade unica no Portal; jobs, tentativas e sessoes externas referenciam essa identidade.
- Credenciais permanecem cifradas no cadastro e sao disponibilizadas somente ao executor autorizado. O navegador nao recebe segredos do provedor ou das integracoes.

## Levantamento inicial, antes da implementacao

- `CliToolCatalog` conhece Claude, Codex, Gemini e Copilot; lista binarios permitidos e aliases dos provedores.
- `CliExecutableResolver` resolve o caminho pelo usuario e projeto. Quando ha dono conhecido, caminho ausente nao recebe fallback para outro usuario ou maquina.
- `AgentExecutionBackendNameResolver` e `ChatClientRouter` ainda nao reconhecem Kiro como CLI. Apenas cadastrar o provedor pode levar a uma rota de API inadequada ou a um erro.
- `CliSessionManager` possui tratamento especifico para argumentos, entrada padrao, login, modelo e retomada de cada CLI.
- `CliJsonRunOutput` interpreta formatos dos provedores atuais; JSONL do Kiro precisa de adaptacao e amostras proprias.
- `CliMcpGatewayLaunch` injeta somente o gateway do multiagentes e restringe servidores pessoais de maneiras diferentes por ferramenta.
- `PersonalSettingsHubPage.tsx` tem a lista explicita das quatro CLIs atuais.
- Kiro CLI 3.1.0 localizado na instalacao por usuario LocalAppData/Kiro-Cli; o PATH do processo atual ainda nao o continha.

## Diferencas a considerar

| Tema | Documentacao atual do Kiro | Decisao proposta para o multiagentes |
| --- | --- | --- |
| Plataforma | A CLI documenta Windows 11/PowerShell, macOS e Linux. | Validar primeiro o Windows do Worker e o binario instalado; nao presumir necessidade de WSL. |
| Motor | V2 e V3 coexistem e os padroes variam conforme a invocacao. | Versionar o contrato e selecionar o motor explicitamente. V3 e candidato inicial, sujeito a prova. |
| Execucao | Headless aceita instrucao por stdin e eventos stream-json. | Aproveitar o executor atual com um adaptador Kiro; comprovar o contrato de eventos. |
| ACP | A CLI tambem oferece Agent Client Protocol, com JSON-RPC em stdin/stdout. | Avaliar como alternativa caso sejam necessarias permissoes interativas durante a execucao. Nao misturar ACP com JSONL headless. |
| Autenticacao | Login local e chave de automacao sao mecanismos diferentes; a sessao de navegador tem precedencia documentada. | Verificar qual identidade realmente executa. Nao presumir que a chave injetada substitui uma sessao previamente autenticada. |
| Contexto | Agentes, resources, skills, MCPs e powers podem adicionar contexto e ferramentas. | Materializar somente o perfil aprovado pelo Portal, com heranca e precedencias comprovadas. |
| Hooks | O esquema e os eventos do Kiro diferem dos demais clientes. | Traduzir payloads e respostas; testar cada comportamento exigido pelo projeto. |
| Consumo | A chave de automacao consome creditos da assinatura. | Separar tokens, creditos e custo; ausencia de medicao fica explicita. |

Fontes: [instalacao](https://kiro.dev/docs/getting-started/installation/), [headless](https://kiro.dev/docs/cli/headless/), [autenticacao](https://kiro.dev/docs/getting-started/authentication/), [ACP](https://kiro.dev/docs/cli/acp/), [agentes](https://kiro.dev/docs/custom-agents/configuration-reference/), [hooks](https://kiro.dev/docs/hooks/).

## Etapa 0 - Prova de compatibilidade antes de alterar a arquitetura

**Checklist: 5/11 concluidas; 6 abertas. Estado: compatibilidade local comprovada parcialmente.** Evidencias: chamadas nativas registradas no [andamento](#registro-de-andamento-da-implementacao) e [testes do contrato Kiro](../../tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroCompatibilityTests.cs).

- [x] Confirmar local do executavel e versao exata da CLI no Windows: Kiro CLI 3.1.0, binario kiro-cli.exe da instalacao por usuario.
- [x] Capturar help, capacidades e modelos disponiveis sem executar desenvolvimento de produto: V3, stdin, stream-json e resume-id presentes; catalogo retornou auto e modelos por conta.
- [ ] VALIDACAO: comparar a autenticacao do login local com a de automacao em ambiente isolado. A sessao corporativa prevaleceu no teste; falta comprovar a chave sem esse login.
- [x] Fazer uma chamada minima e capturar stdout, stderr, codigo de saida e eventos, sem segredos: exit 0, resposta KIRO_COMPAT_OK, eventos runStarted/sessionUpdate/runFinished.
- [ ] VALIDACAO: comprovar interrupcao de uma execucao em curso e encerramento das ferramentas filhas. Ferramentas locais ja comprovadas no item seguinte; token previamente cancelado nao substitui esta prova.
- [x] Comprovar ferramentas locais em fixture isolada: MCP simulado de leitura, shell echo e escrita; capturar os payloads nativos sem acionar o harness. Interrupcao de uma atividade em curso no Portal continua pendente.
- [ ] VALIDACAO: comprovar uma chamada MCP de leitura usando exclusivamente o gateway autorizado para essa execucao.
- [x] Selecionar headless V3 para o primeiro adaptador: o stream contem payload ACP e evento terminal explicito. Prova de retomada por resume-id retornou o mesmo marcador na mesma sessao. ACP interativo continua opcao posterior.
- [ ] VALIDACAO: provar separadamente CLI local no fluxo do Portal e servico remoto, com as capacidades e a identidade efetiva de cada canal.
- [ ] DEPENDENCIA: receber endpoint/documentacao da API que o operador informou que vai levantar; verificar contrato e credencial antes de implementar esse transporte.
- [ ] OPCIONAL: avaliar cloud gerenciada separadamente, incluindo suporte ao repositorio Azure DevOps e acesso ao gateway do ambiente.

Aceite: relatorio curto por canal com versao, transporte escolhido, autenticacao comprovada, amostras sanitizadas e lacunas. A homologacao local nao comprova a remota. Componente indisponivel vira pendencia de configuracao apresentada ao humano; nao dispara outra LLM ou outra atividade automaticamente.

Evidencia inicial: chamadas minimas Kiro realizadas em pasta temporaria com perfil de teste. A sessao corporativa IAM Identity Center prevaleceu sobre a chave de automacao mesmo com diretorios de configuracao temporarios; a chave fornecida ainda nao foi comprovada isoladamente. Nenhuma chamada ao MCP do harness foi realizada, pois o harness permanece desligado nesta sessao.

## Etapa 1 - Catalogo, identidade e prontidao

**Checklist: 6/7 concluidas; 1 aberta. Estado: catalogo, roteamento e prontidao por canal implementados; host remoto ainda nao definido.** Evidencias: [catalogo](../../src/backend/PeopleBudget.Orchestrator.Domain/Catalogs/CliToolCatalog.cs), [testes de roteamento](../../tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Runtime/Execution/Routing/ChatClientRouterTests.cs) e [escopo efemero de credencial](../../src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliProviderLaunchScope.cs).

- [x] Cadastrar a chave canonica `kiro`, o backend `kiro-cli` e o binario oficial kiro-cli.exe; descoberta inclui a instalacao LocalAppData/Kiro-Cli.
- [x] Modelar prontidao e selecao independentes de Local, Remoto e API: DTO por canal com configuracao, autenticacao, executor e capacidades. Local pronto nao habilita Remoto nem API. Remoto fica nao configurado; selecao explicita nao suportada e recusada antes de enfileirar, sem fallback para Local. Testes do servico e do disparo aprovados.
- [x] Representar modelo e motor separadamente: V3 explicito e modelo do catalogo em --model; auto observado na CLI e incluido no seed.
- [ ] VALIDACAO: comprovar instalacao, autenticacao e capacidades por usuario/projeto no host do Worker remoto. O resolvedor existente foi reutilizado e a prova local passou; a remota nao foi executada.
- [x] Adaptar prontidao e roteamento: chave Kiro nao marca API de inferencia como pronta, nao aciona PreferApiWhenTokenPresent e nao seleciona OpenAI. API direta fica nao homologada.
- [x] Reutilizar a persistencia cifrada de credenciais do Portal e entregar a chave somente ao processo filho, por escopo efemero de usuario/projeto, sem arquivo .env, variavel global ou segredo em argumento/log. Validacao da chave sem login local permanece pendente.
- [x] Preservar a arquitetura de credenciais das integracoes no gateway existente; o adaptador nao copia tokens de Jira, Azure, MongoDB ou Datadog para o perfil Kiro. Chamada real ao gateway ainda nao realizada.

Aceite: usuario seleciona Kiro e enxerga instalacao/autenticacao corretas; outro usuario ou host nao herda essa prontidao. Modelo inexistente produz diagnostico claro, sem troca silenciosa de provedor.

## Etapa 2 - Executor e eventos

**Checklist: 5/6 concluidas; 1 aberta. Estado: adaptador implementado e retomada local real aprovada; homologacao no Portal pendente.** Evidencias: [executor](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliSessionManager.cs), [parser V3](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroRunOutput.cs) e [testes do contrato](../../tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroCompatibilityTests.cs). Creditos ainda nao homologados na exibicao/persistencia do Portal.

- [x] Adicionar adaptador Kiro para fornecer prompt por stdin e selecionar modelo/motor explicitamente; testes de argumentos aprovados.
- [x] Tratar status final, truncamento e ausencia de runFinished: mesmo com exit 0 do processo, contrato incompleto nao vira sucesso. Casos cobertos na suite de CLI.
- [x] Adaptar resposta final, chamadas de ferramentas e contagem de turnos aos contratos existentes. Creditos ficam separados em ProviderCredits; exibicao/persistencia de creditos no Portal ainda nao homologada.
- [ ] VALIDACAO: testar a matriz de UTF-8, caminhos com espacos, prompts longos e separacao entre stdout estruturado e stderr.
- [x] Implementar encerramento da arvore do processo no finally do executor stdin. Caminho com token ja cancelado foi exercitado; interrupcao em curso e persistencia do estado no Portal continuam pendentes.
- [x] Separar creditos por turno de totais da sessao; nao converter creditos para tokens ou dolares. O parser retorna Usage nulo quando nao ha tokens medidos. Eventual estimativa existente do Portal deve continuar identificada como estimativa, nunca como medicao do Kiro.

Aceite: uma etapa simples chega a resultado final no Portal com eventos legiveis, cancelamento funcional e consumo identificado como medido ou nao informado.

## Etapa 2B - API/servico remoto e distribuicao da execucao

**Checklist: 5/12 concluidas; 7 abertas. Estado: contratos e persistencia implementados; operacao remota ainda nao homologada.** Evidencia: [registro do backend](../../src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Execution/MicrosoftAgentFrameworkExecutionBackend.cs). A falta de endpoint impede a API direta; nao comprova nem substitui o piloto da CLI no Worker remoto.

- [x] Registrar kiro-cli no backend existente do Worker, reutilizando o mesmo adaptador de processo. Nenhum novo servico remoto ou contrato de API foi inventado; operacao em outro host ainda nao homologada.
- [ ] VALIDACAO: homologar CLI no Worker remoto como transporte inicial e comprovar identificacao do host/canal no Portal. API direta e cloud sao transportes separados.
- [ ] VALIDACAO: comprovar autorizacao, fila, heartbeat e posse de execucao existentes com Kiro, distinguindo o host remoto do host da API e do usuario local.
- [x] Implementar o vinculo duravel e integrar ao ciclo existente de inicio, consulta, cancelamento e retomada. RequestId identifica a execucao; journal grava ID nativo assim que observado, blocos entregues, contexto e resultado. Compare-and-swap impede dois inicios do mesmo turno. Inicio/cancelamento sem confirmacao fica Uncertain e exige reconciliacao, nunca reenvio automatico. Rotas existentes reutilizadas. Homologacao do ciclo remoto permanece nos itens de validacao.
- [x] Consultar o mesmo RequestId apos perda de resposta HTTP, sem repetir o POST. Backend devolve a execucao anterior para a mesma solicitacao e rejeita reutilizacao do ID com outro conteudo. No executor, estado Starting/Running/Uncertain recuperado do banco impede novo spawn. Testes de timeout, concorrencia e objetos reiniciados aprovados; prova nativa recuperou sessao em outro processo do adaptador. Reinicio do servico Worker remoto ainda depende de host.
- [ ] VALIDACAO: comprovar checkout pelo repositorio e commit esperados. Caminhos locais do Windows nao podem ser enviados como se existissem no servidor remoto.
- [x] Explicitar o contrato de dados: contexto/skills autorizadas por snapshot do Portal e stdin; codigo no checkout do executor; diff/commit/testes nos registros existentes; artefatos como arquivos do executor com referencias explicitas. SharedFilesystem=false. Referencia nao promete download pelo disco da API. Checkout ausente no executor Kiro nao recebe fallback para o diretorio corrente. Transferencia real e disponibilizacao dos arquivos remotos dependem da configuracao/homologacao daquele host.
- [ ] VALIDACAO: validar toolchain e dependencias no executor remoto. Declarar capacidades antes de aceitar uma atividade que exige build/testes indisponiveis naquele host.
- [ ] VALIDACAO: comprovar acesso autenticado do executor ao gateway MCP. localhost do executor remoto nao aponta para a API da maquina do usuario.
- [x] Preservar cursor por tentativa no progresso persistido e deduplicar respostas no Portal. Sequence crescente e escrita condicional impedem um snapshot atrasado de substituir um novo; merge por RunId/Sequence mantem historico e rejeita regressao ao reconectar. Novo processo publica outra tentativa sem apagar a anterior. Trata metadados de progresso; stdout bruto continua na trilha existente. Testes MongoDB e frontend aprovados.
- [ ] VALIDACAO: distinguir desconexao do cliente de cancelamento do trabalho remoto; confirmar encerramento ou apresentar cancelamento pendente, sem afirmar que o job parou.
- [ ] VALIDACAO: comprovar limites de concorrencia, timeout e consumo por usuario/projeto e registro do executor efetivo. A medicao de creditos Kiro no Portal ainda requer trabalho especifico.

Aceite: uma atividade remota pode iniciar, perder conexao, reconectar e ser cancelada/retomada sem job duplicado, entrega perdida ou acesso ao repositorio errado. O Portal apresenta o resultado real e os IDs de correlacao.

## Etapa 3 - Contexto, ferramentas e controles

**Checklist: 8/10 concluidas; 2 abertas. Estado: contexto, permissoes e retomada comprovados na CLI instalada; gateway e hooks reais ainda precisam de prova no Portal.** Evidencias: [perfil privado](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroLaunchProfile.cs), [contexto e anexos](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroResourceBundle.cs), [testes de recursos/permissoes](../../tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroResourceBundleTests.cs), [payloads dos hooks](../../tests/PeopleBudget.Orchestrator.Hooks.UnitTests/KiroHookPayloadTests.cs) e [testes negativos de configuracao](../../tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroCompatibilityTests.cs).

- [x] Criar perfil Markdown V3 privado por identidade da execucao, com prompt do Portal, recursos explicitos e ferramentas do gateway. KIRO_HOME e nome do agente derivados da identidade; arquivos sem credenciais.
- [x] Fornecer AGENTS.md compacto, steering da etapa e somente skills/anexos atuais autorizados pelo Portal. O envelope devolve o conteudo do cadastro, sem descobrir skills residuais no disco. Instrucoes entram como recursos explicitos, skills por skill:// e disclose_context; heranca automatica permanece desligada. CLI 3.1.0 confirmou instrucao inicial e leitura real do anexo, inclusive em subpasta Git com espacos.
- [x] Atualizar o contexto na retomada sem criar outra sessao nem repetir o desenvolvimento. Hash inclui instrucoes, skills, anexos e ferramentas; mudanca envia instrucao e manifesto com os caminhos atuais para evitar cache da skill ja ativada. Prova real em tres turnos confirmou contexto original, atualizado e restaurado, com o mesmo ID nativo.
- [ ] VALIDACAO: comprovar o gateway unico e o isolamento completo de MCPs globais, workspace, powers, recursos e hooks pessoais. O perfil e a conferencia previa existem; o piloto completo ainda nao ocorreu.
- [x] Avaliar as flags: no Kiro 3.1.0 um MCP inesperado do workspace iniciou mesmo com includeMcpJson:false. Adicionada conferencia previa da configuracao do workspace contra o gateway aprovado; MCP divergente ou hook adicional e sinalizado antes de iniciar o processo. Testes unitarios e chamada pelo adaptador real aprovados. Isolamento completo de todos os recursos ainda requer piloto.
- [x] Capturar payloads reais snake_case de execute_pwsh, fs_write e mcp_compat_compat_read em testes isolados; normalizar shell/escrita para as politicas existentes e gerar hooks V3. Validacao dos hooks do Portal em execucao real continua no piloto.
- [ ] VALIDACAO: atualizar o binario publicado dos hooks e comprovar em execucao real commit com `-n`, escopo e revisao MongoDB somente para alteracao de acesso a dados. Payloads normalizados no codigo; ma-hooks.dll publicado ainda anterior a essas alteracoes. Nenhum comando do ma-hooks foi executado nesta sessao, que permanece com harness desligado.
- [x] Aplicar permissoes nativas de MCP/skill a partir das ferramentas e skills autorizadas ao agente; negar powers e subagentes nativos. MCP simulado expos duas ferramentas e a CLI chamou somente allowed_read, sem chamar forbidden_read. Testes de roteamento conferem o envelope do agente e seu diretorio de execucao. Autoaprovacao de ferramentas da CLI nao equivale a aprovacao humana de planejamento ou handoff; prova pelo gateway real permanece no item aberto acima.
- [x] Comprovar o headless com --no-interactive: chamadas reais de contexto, ativacao de skill/leitura de anexo, MCP permitido e retomada encerraram com sucesso sem entrada no terminal. Esta prova cobre essas capacidades; ferramentas que exijam interacao futura precisam de contrato proprio, sem autoaprovar gates humanos.
- [x] Recusar sessoes restritas de scripts de banco antes de resolver/iniciar o executavel, com diagnostico explicito. Habilitacao dessas sessoes fica pendente de homologacao especifica.

Aceite: o perfil usa somente ferramentas autorizadas e mantem os controles do projeto. Falha operacional de MCP e relatada como tal, preservando a atividade para decisao humana.

Fontes: [configuracao MCP](https://kiro.dev/docs/mcp/configuration/), [configuracao de agentes](https://kiro.dev/docs/custom-agents/configuration-reference/), [hooks](https://kiro.dev/docs/hooks/), [codigos de saida](https://kiro.dev/docs/reference/exit-codes/).

## Etapa 4 - Retomada e aprovacoes humanas

**Checklist: 4/7 concluidas; 3 abertas. Estado: vinculo duravel e retomada em outro processo do adaptador comprovados; ciclo humano e piloto do Worker remoto pendentes.** Evidencias: [protecoes contra repeticao](../../src/backend/PeopleBudget.Orchestrator.AgentFramework/Providers/Cli/CliChatClient.cs) e [testes de retomada com falha](../../tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Providers/Cli/CliChatClientTests.cs). A prova nativa de dois turnos consta no andamento.

- [x] Capturar sess_ do evento terminal e vincular ao identificador interno da conversa. Retomada usa somente resume-id; prova nativa preservou o ID e o marcador anterior.
- [x] Compor identidade da conversa com execucao/etapa existentes, usuario, projeto, agente e repositorio; selecionar motor V3 explicitamente. Mapeamento do ID externo reside na memoria do Worker; recuperacao duravel apos reinicio continua pendente.
- [x] Persistir canal, executor, conta, usuario/projeto, repositorio, ID externo, hash do contexto e blocos entregues em cli_durable_sessions, com IDs CSUUID. Store novo recupera a conversa; mapa em memoria e apenas cache. Binding divergente e recusado. Prova real em dois processos separados do adaptador retomou a memoria da sessao nativa sem reenviar o marcador original; servico remoto ainda sem maquina para homologacao.
- [x] Comprovar retomada explicita por ID em dois turnos reais pelo adaptador .NET. Testes de falha e resposta vazia garantem que nao ha fallback para repetir o desenvolvimento. ID desconhecido no Worker produz diagnostico, sem recriar a sessao silenciosamente.
- [ ] VALIDACAO: comprovar aprovacao humana do plan.md depois do item 2. No cenario de 4/5 CAs aprovados, o item 3 verifica os quatro aprovados e preserva o quinto como pendente fora do escopo aprovado.
- [ ] VALIDACAO: comprovar aprovacao humana em cada handoff, sem permitir que autoaprovacoes internas do Kiro avancem o workflow.
- [ ] VALIDACAO: comprovar parecer tecnico reprovado como pendencia para decisao humana e PR em rascunho quando aplicavel.

Aceite: aprovar/ajustar retoma a atividade e o agente certos, sem criar execucoes duplicadas, perder checklists ou mudar de repositorio.

## Etapa 5 - Portal, sincronizacao e entrega gradual

**Checklist: 10/13 concluidas; 3 abertas. Estado: codigo e testes entregues localmente; telemetria e canais distintos implementados. Configuracao remota, prova visual/integrada, publicacao e sincronizacao ainda pendentes.** Evidencias: [configuracao pessoal](../../src/frontend/src/pages/Configuracao/PersonalSettingsHubPage.tsx), [habilitacao de provedores](../../src/frontend/src/components/settings/LlmProvidersModule.tsx), [migration M100](../../src/backend/PeopleBudget.Orchestrator.Migrations/Scripts/M100_KiroCliProvider.cs), [teste de idempotencia/CSUUID](../../tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroCatalogMigrationTests.cs) e [renderizador MCP](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/HarnessMcpConfigRenderer.cs). Frontend: 209 testes e build aprovados. Aplicacao e conferencia do banco e dos processos registradas no andamento abaixo.

- [x] Incluir Kiro no catalogo, no seed de modelos e na configuracao pessoal. Portal explica chave de automacao, precedencia do login e instalacao manual; frontend compilado e testes aprovados. Cadastro no banco confirmado apos aplicar a migration.
- [x] Implementar em settings/personal a habilitacao explicita de provedores do catalogo pelo administrador, incluindo Kiro. Ao habilitar, abrir configuracao de chave e disponibilizar caminho em Ambiente, no projeto selecionado; perfil restrito segue configurando apenas provedores liberados. Tres testes de UI (habilitacao, recusa e perfil restrito) e 35 testes existentes de configuracao/permissoes aprovados. Nenhuma concessao automatica ao abrir a tela.
- [x] Exibir Local e Remoto no disparo com configuracao, autenticacao, executor, capacidades e prontidao independentes. Remoto aparece pendente e desabilitado; API direta tambem fica explicitamente nao homologada. Teste de componente confirma Local disponivel sem liberar Remoto.
- [ ] DEPENDENCIA/IMPLEMENTACAO: apos definir maquina/conta remotas, cadastrar configuracao propria, comprovar toolchain/gateway e completar a selecao do executor autorizado antes de liberar Remote. Operador confirmou em 2026-11-07 que ainda nao existe maquina remota definida. Os campos de prontidao nao inventam essa configuracao nem a herdam de Local.
- [x] Implementar persistencia de creditos por tentativa no progresso, junto de modelo solicitado, motor V3, canal, executor e sessao externa; exibir na tela ao vivo sem converter creditos em tokens/dolares. Ausencia continua nao medida, zero continua zero. Testes do store e do componente aprovados; ferramentas/tentativas continuam visiveis no painel existente.
- [ ] VALIDACAO: confirmar no Portal em execucao real os creditos, modelo solicitado, motor, tentativas e ferramentas. Teste de componente e persistencia em MongoDB nao substituem essa prova visual/integrada.
- [x] Criar M100_KiroCliProvider, versao 1.99.0, idempotente, com IDs CSUUID e preservacao de customizacoes/concessoes existentes. Testes com MongoDB isolado aprovados; registro incluido no Program.cs.
- [x] Aplicar exclusivamente a migration 1.99.0 no banco workflow-ai em 2026-11-06 e conferir os documentos: um provedor kiro ativo, um pre-requisito cli-kiro e um registro de historico; modelo auto e IDs CSUUID, sem endpoint de inferencia configurado.
- [x] Recompilar API, RAG e Worker sem erros e reiniciar os quatro servicos locais em 2026-11-06: API 6678, RAG 6679, Portal Vite 5173 e Worker com mensagem de prontidao no log. Conferencia por portas/processos e logs; sem chamada HTTP de saude ao Orchestrator nesta sessao.
- [x] Atualizar seeds e renderizadores de MCP e skills para .kiro; arquivos gerados sao projecoes. Sincronizacao real no Portal ainda pendente.
- [x] Executar suites automatizadas de regressao do backend e frontend, incluindo os contratos dos demais provedores. Nao equivale a piloto real de cada CLI.
- [ ] VALIDACAO: executar um piloto por canal, com usuario, repositorio e atividade de baixo impacto, incluindo ciclo completo de aprovacao/ajuste e falha/reconexao no remoto.
- [x] Documentar habilitacao e reversao abaixo; execucao desses procedimentos no ambiente ainda pendente.

Aceite: outro usuario recebe o cadastro pela sincronizacao e configura os canais autorizados; pilotos local e remoto completos com evidencias antes da liberacao geral dos respectivos canais.

## Pontos provaveis de alteracao

| Area | Arquivos/componentes existentes |
| --- | --- |
| Catalogo e roteamento | `src/backend/PeopleBudget.Orchestrator.Domain/Catalogs/CliToolCatalog.cs`; `AgentExecutionBackendNameResolver`; `MicrosoftAgentFrameworkExecutionBackend`; `ChatClientRouter` |
| Spawn e eventos | `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliSessionManager.cs`; `CliExecutableResolver`; `CliJsonRunOutput`; `CliConversationStore`; `CliSessionUsageLedger` |
| Execucao remota | `EExecutionDriver`; `ExecutionWorkerOptions`; fila/claim/heartbeat do Worker; contrato `IAgentExecutionBackend` e adaptador remoto quando necessario |
| Autenticacao e prontidao | `LlmProviderReadinessService`; `CliReadinessProbe`; configuracao de credenciais/CLI do usuario |
| MCP, hooks e sincronizacao | `CliMcpGatewayLaunch`; `CliApprovalLaunch`; `CliToolRestrictionArgs`; `HarnessMcpConfigRenderer`; renderizadores de agentes/skills/hooks |
| Portal | `src/frontend/src/pages/Configuracao/PersonalSettingsHubPage.tsx`; `LlmProvidersPage`; `LlmConfigSlider`; exibicao da execucao ao vivo |
| Persistencia | `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/llm_providers.json`; nova migration com numero definido no momento da implementacao |
| Testes | Suites existentes de catalogo, roteamento, argumentos, eventos, retomada, permissoes, sincronizacao e workflow humano |

Preferir adaptador/perfil por capacidade nos pontos necessarios, reaproveitando os contratos atuais. Nao incluir uma reescrita geral dos quatro provedores como pre-requisito.

## Criterios de aceite da integracao

- [ ] CA-01: Kiro selecionavel e identificado corretamente por usuario/projeto/host.
- [ ] CA-02: execucao real com resposta final e chamada MCP de leitura pelo gateway autorizado.
- [ ] CA-03: arquivos gerados reproduziveis pela sincronizacao, sem segredos e sem incorporacao indevida de configuracao pessoal.
- [ ] CA-04: ferramentas, erros, cancelamento e uso apresentados corretamente no Portal.
- [ ] CA-05: retomada por ID preserva atividade, repositorio, papel e checklist, sem duplicacao.
- [ ] CA-06: aprovacao humana apos item 2 e nos handoffs; conferencia de diff respeita o subconjunto de CAs aprovado.
- [ ] CA-07: commit -n e aplicabilidade MongoDB preservados; pendencia tecnica encaminhada ao humano.
- [ ] CA-08: demais provedores sem regressao e piloto ponta a ponta aprovado pelo operador.
- [ ] CA-09: canais local e remoto configuraveis e homologados separadamente, sem fallback silencioso entre eles.
- [ ] CA-10: servico remoto opera com repositorio/commit corretos, gateway acessivel e job unico mesmo apos timeout/reconexao.
- [ ] CA-11: cancelamento e retomada remotos comprovados; eventos, uso e artefatos reconciliados no mesmo registro do Portal.
- [ ] CA-12: modalidade API oficial somente habilitada com contrato oficial exercitado; a chave da CLI nao e interpretada como chave de inferencia OpenAI.

## Decisoes ainda abertas

1. Canal remoto inicial: CLI no Worker existente. API direta aguarda endpoint/documentacao que o operador informou que vai levantar. Cloud gerenciada permanece alternativa nao homologada.
2. Versao exercitada: Kiro CLI 3.1.0, motor V3 headless. Mudancas de versao exigem repetir as provas de eventos, hooks e precedencias.
3. Escolher autenticacao suportada pelo plano/conta e pelo ambiente de execucao, com identidade comprovada.
4. Confirmar modelos disponiveis na conta, sem presumir catalogo ou precos.
5. Escolher as atividades de piloto de cada canal. Nenhuma ISSUE existente sera executada como parte apenas deste planejamento.

Proximo passo de homologacao: atualizar os hooks publicados, sincronizar e executar o piloto local; depois comprovar o Worker no host remoto. O catalogo ja foi aplicado pela migration 1.99.0 e o reinicio anterior dos quatro servicos ainda nao inclui estas ultimas alteracoes. A API direta aguarda o endpoint/documentacao que o operador vai levantar. Nenhuma atividade foi iniciada manualmente para homologacao nesta sessao.

## Registro de andamento da implementacao

### Revisao de 2026-11-07 - implementacoes duraveis

- Confirmacao do operador: ainda nao existe maquina remota definida. Local, Remoto e API tem estados separados. Remoto permanece nao configurado e nao habilitado; configurar o executor e seu acesso depende dessa definicao. A API direta continua aguardando endpoint/documentacao. Estes dois fatos nao sao convertidos em disponibilidade por causa de um binario ou token local.
- Inicio: RequestId reutiliza o proprio ID da execucao. Hash da solicitacao impede reutilizar a chave com outro conteudo. Repeticao consulta o registro existente, sem criar outro job; insercao concorrente pelo mesmo ID e reconciliada. A reconciliacao tambem repara a projecao da atividade quando ela ainda nao referencia o job, preservando uma execucao posterior. Apos timeout o navegador consulta execucao e atividade antes de navegar, sem reenviar POST automaticamente.
- Persistencia: [journal](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroSessionJournal.cs) e [store MongoDB](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/MongoCliDurableSessionStore.cs) gravam vinculo, ID nativo observado, estado, resultado, contrato de dados, contexto e blocos entregues em cli_durable_sessions. _id, ConversationId e vinculos Guid usam CSUUID. Compare-and-swap por Revision rejeita escritores atrasados. O [adaptador de escopo](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/ScopedCliDurableSessionStore.cs) abre o acesso scoped ao banco por operacao, sem capturar IMongoDatabase no singleton do gerenciador.
- Recuperacao: prova real com Kiro 3.1.0 em dois processos separados do adaptador, com journal serializado em fixture local, respondeu ACK no primeiro e recuperou o marcador apenas pela conversa no segundo. Ambos retornaram Success=true, RecoveredExternalSession=true e Status=Completed; blocos entregues passaram de 1 para 2. Nenhum gateway/hook do harness foi chamado. Evidencias: logs/kiro-durable-native-first.log e logs/kiro-durable-native-second.log. Nao equivale a reiniciar/homologar o servico Worker remoto; o teste MongoDB separado comprova a persistencia real usada pelo produto.
- Timeout/interrupcao: journal Starting/Running/Uncertain e consultado antes do spawn e nao permite um inicio substituto. Cancelamento sem confirmacao nao e apresentado como encerramento nativo confirmado. Sessao concluida pode ser retomada no mesmo executor; bindings de canal, maquina, conta, usuario/projeto e repositorio divergentes sao recusados. A identidade da tentativa distingue uma nova instrucao igual de uma duplicacao da mesma invocacao.
- Dados: [contrato de transferencia](../../src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliExecutionTransfer.cs) explicita snapshot/stdin, checkout do executor, registros de resultado e referencias de artefatos, com SharedFilesystem=false. Arquivo remoto referenciado nao e presumido existente no disco da API. A configuracao do host precisa definir/homologar a disponibilizacao desses arquivos antes de liberar o canal.
- Progresso: [store](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/MongoExecutionProgressStore.cs) so aceita Sequence posterior por RunId; o [merge do Portal](../../src/frontend/src/hooks/useExecutionProgress.ts) deduplica e preserva historico. [Painel](../../src/frontend/src/pages/Executions/ExecutionProgressPanel.tsx) mostra creditos medidos, modelo solicitado, motor, canal, executor e ID externo. Ausencia de creditos permanece nao medida; nao ha conversao para tokens ou dolares.
- Regressao: suites completas AgentFramework 631, Application 1.425, Domain 1.012, Infrastructure 1.796, Integration 343, Hooks 844 e TdnExtractor 54: 6.105 casos distintos aprovados. A execucao completa inicial encontrou 218 falhas de inicializacao da integracao por registro singleton consumindo banco scoped; corrigido com escopo por operacao e a suite Integration inteira foi repetida, com 343 aprovados. Infrastructure tambem repetida depois da correcao, com 1.796 aprovados; os 67 testes dos handlers de atividade passaram apos o ajuste final da projecao. Nao foi uma unica execucao final de todas as suites.
- Frontend: suite completa de 214 testes aprovada, seguida dos quatro testes novos de reconciliacao de inicio; 218 casos distintos aprovados. Reexecucoes dos componentes/servicos alterados aprovadas. Builds do frontend e do Worker aprovados; o Worker foi compilado em logs/kiro-worker-artifacts porque o processo em execucao bloqueia as DLLs de sua pasta normal. Nenhum servico em execucao foi interrompido nesta revisao.
- Evidencias: logs/kiro-durable-solution-tests.log (inclui a primeira falha), logs/kiro-durable-integration-retest.log, logs/kiro-durable-infra-postfix-tests.log, logs/kiro-durable-launch-final-tests.log, logs/kiro-durable-frontend-final-tests.log, logs/kiro-durable-launch-frontend-tests.log e logs/kiro-durable-release-frontend-build.log. Publicacao, sincronizacao e piloto do Portal continuam abertos; nao houve commit ou push nesta revisao.

- Etapa 3: o contexto nativo agora recebe AGENTS.md compacto e steering com as instrucoes compostas da etapa. Skills e anexos sao snapshots do cadastro autorizado ao agente, com paths relativos; arquivos residuais nao entram por descoberta automatica. O roteador exige o envelope quando existem skills atribuidas. Nao basta o arquivo existir em disco para afirmar que o modelo recebeu seu conteudo.
- Provas reais com Kiro CLI 3.1.0, login corporativo existente e fixtures isoladas: instrucao inicial e skill/anexo recebidos, inclusive em subpasta de repositorio Git com espacos; MCP simulado chamou allowed_read e nao chamou forbidden_read; todas encerraram sem entrada humana no terminal. Nenhuma API do Orchestrator ou comando ma-hooks foi chamado. Evidencias locais: logs/kiro-stage3-native-context.log, logs/kiro-stage3-native-nested.log e logs/kiro-stage3-native-mcp.log.
- A retomada revelou que o Kiro conservava a instrucao inicial e o corpo de skills ja ativadas. Corrigido com hash do contexto completo, snapshots por conteudo e atualizacao explicita de instrucoes/caminhos na mesma sessao. A prova final em tres turnos confirmou instrucao/anexo atualizados e posterior restauracao do contexto original, preservando o ID nativo. Evidencia: logs/kiro-stage3-native-resume.log. A recuperacao depois de reiniciar o Worker continua pendente na Etapa 4.
- Regressao final da etapa 3: 631 testes AgentFramework, 1.784 Infrastructure e 844 Hooks aprovados, total 3.259, zero falhas/ignorados. Os testes de hooks sao em processo, com dependencias simuladas, incluindo commit -n e revisao MongoDB conforme o diff. Evidencias: logs/kiro-stage3-af-final-tests.log, logs/kiro-stage3-infra-final-tests.log e logs/kiro-stage3-hook-tests.log. A compilacao ocorreu nestas suites; nao substitui o piloto do Portal. Avisos de pacotes/analisadores existentes continuam nos logs.
- Antes do piloto completo ainda e necessario atualizar os executores em execucao e o binario publicado dos hooks, sincronizar e comprovar gateway/controles reais. O reinicio anterior dos servicos foi anterior a estas mudancas. Estes itens seguem abertos; o teste desta sessao nao utilizou nem persistiu chave de automacao.

- Branch criada: `ricardo-perdigao-kiro`.
- Provas nativas no Kiro CLI 3.1.0: resposta minima, retomada pelo mesmo ID, MCP simulado de leitura, shell echo e escrita de arquivo somente em pasta temporaria.
- Perfil Markdown V3 em KIRO_HOME comprovado. O teste com JSON e KIRO_AGENT_CONFIG_DIR retornou agente indisponivel; esse formato nao e usado pelo adaptador.
- Autenticacao: whoami continua mostrando login corporativo. A chave temporaria nao foi persistida e sua validacao isolada segue pendente.
- Adaptador .NET com a CLI instalada: dois turnos com exit 0 e KIRO_MANAGED_OK, mesmo sess_ nas duas chamadas; creditos por turno presentes e tokens medidos ausentes. stderr vazio. Executado novamente apos a protecao de configuracao do workspace.
- Teste negativo pelo adaptador: configuracao MCP inesperada recusada antes de iniciar o Kiro, com KIRO_WORKSPACE_CONFIG_REPORTED_BEFORE_LAUNCH. Nao altera nem remove configuracao pessoal.
- Backend: 6.076 casos distintos aprovados, considerando as suites completas e as reexecucoes dos componentes alterados. A primeira execucao completa encontrou uma assercao antiga de quatro CLIs; atualizada para cinco e a suite Application inteira passou. Demais alteracoes posteriores receberam testes direcionados; nao se trata de uma unica execucao completa final.
- Frontend inicial: 206 testes em 42 arquivos aprovados e build aprovado. Apos o ajuste de Configuracao pessoal: suite completa com 209 testes em 43 arquivos e novo build aprovados. Sem validacao visual ou atividade real no Portal nesta sessao.
- Evidencias locais ignoradas pelo Git: logs/kiro-full-tests.log, logs/kiro-app-rerun.log, logs/kiro-af-rerun.log, logs/kiro-final-infra.log, logs/kiro-profile-final.log, logs/kiro-frontend-tests.log e logs/kiro-frontend-build.log. Nenhum segredo no plano ou nas amostras registradas.
- Migration M100/1.99.0 registrada no Program.cs e aplicada com sucesso no banco workflow-ai em 2026-11-06, por solicitacao do operador. A conferencia encontrou o arquivo M100 criado sem o registro na lista executavel; essa omissao foi corrigida antes da aplicacao. Build do projeto Migrations aprovado, zero erros.
- Comando executado: dotnet run --project src/backend/PeopleBudget.Orchestrator.Migrations --no-build --no-launch-profile -- up 1.99.0. Saida: [OK] 1.99.0 aplicada com sucesso. Somente essa versao foi executada.
- Conferencia somente leitura apos aplicacao: AppliedRecords=1, ProviderRecords=1, PrerequisiteRecords=1, DefaultModel=auto, ProviderActive=true, CsUuidIds=true, Verification=OK. Provedor, modelo e pre-requisito usam UUID legado C# (subtipo 03). API e migrator apontam para o mesmo servidor e banco.
- Evidencias locais da aplicacao: logs/kiro-migration-build.log, logs/kiro-migration-apply.log e logs/kiro-migration-verify.log. Piloto do Portal e sincronizacao continuam pendentes.
- Reinicio local solicitado pelo operador em 2026-11-06: API PID 52188 na porta 6678, RAG PID 39144 na porta 6679, Portal PID 31864 na porta 5173 e Worker PID 43456, concorrencia 2 e varredura de 5 segundos. Instancias anteriores encerradas; builds API/RAG/Worker aprovados. Evidencias em logs/kiro-restart-*-build.log e logs/kiro-restart-*.stdout.log; stderr dos quatro servicos vazio na conferencia.
- O utilitario padrao tambem executa sincronizacao do harness. Por isso o reinicio desta sessao foi direto, com processos ocultos e sem chamar ma-hooks ou a API de saude do Orchestrator. A publicacao dos hooks nao foi atualizada: arquivo em disco de 2026-11-05, enquanto HookProtocol.cs recebeu as alteracoes Kiro em 2026-11-06. Essa pendencia permanece na Etapa 3; portas abertas e logs de prontidao nao comprovam o piloto completo.
- Configuracao pessoal: a lista cli-status retorna somente provedores ja liberados, entao inserir Kiro no catalogo nao o tornava configuravel pelo usuario. Adicionada selecao do catalogo por projeto e acao explicita Habilitar provedor para administradores, usando o comando de self-service existente. Usuario/perfil e preferencias sao atualizados apos habilitacao; o padrao anterior e preservado. Caminhos tambem leem a lista do projeto selecionado. Credencial continua sendo salva pelo campo cifrado existente; nenhum token foi gravado por esta alteracao.
- Evidencias desse ajuste: logs/kiro-personal-settings-tests.log (3 testes), logs/kiro-personal-settings-permissions.log (35 testes), logs/kiro-personal-settings-full-tests.log (209 testes) e logs/kiro-personal-settings-build.log (build aprovado). [Teste do fluxo](../../src/frontend/src/components/settings/LlmProvidersModule.test.tsx).

## Correcao do inicio manual no Kiro - 2026-11-07

O MCP e as skills sincronizados nao registravam o evento SessionStart das conversas abertas diretamente no Kiro IDE/CLI V3. Sem esse evento, o modelo lia o bootstrap sem receber o ID original da sessao. Confiar no workspace e necessario, mas nao supre um hook ausente.

- [x] Implementar a projecao do SessionStart no grupo existente `mcp-config`. A primeira revisao usava `.kiro/hooks/peoplebudget-session-start.json`; a revisao dos cinco eventos abaixo usa `harness-session-start.json` e desativa a definicao anterior se ela estiver presente. Definicao derivada do codigo, como os arquivos MCP: nao exige documento de banco nem migration nova. Aparece como pendente ate sincronizar.
- [x] Implementar `kiro-session-start`: receber o payload nativo pelo stdin, reutilizar `SessionContextHook` e entregar texto no stdout. Sem ID, retornar diagnostico sem consultar a API ou criar identidade de fallback. Harness ainda sem resposta ou desligado nao consulta a API.
- [x] Preservar a execucao do Portal: o bootstrap interativo nao roda quando o processo ja recebe o contexto do Portal. A conferencia do workspace aceita somente a definicao gerenciada exata; hooks extras ou alterados continuam sinalizados.
- [x] VALIDACAO: 854 testes de hooks e 210 testes de catalogo/sincronizacao/Kiro aprovados (1.064 no total, zero falhas/ignorados). Inclui evento com ID real, primeira pergunta sem API, retomada ligada/desligada, ausencia de ID sem fallback, execucao pelo Portal sem bootstrap interativo, exportacao sem BOM e segunda varredura sem divergencia. Evidencias locais: logs/kiro-bootstrap-hooks-tests.log e logs/kiro-bootstrap-sync-tests.log. Compilacao dos projetos de hooks e infraestrutura aprovada nessas suites; nao comprova piloto real no IDE.
- [ ] PUBLICACAO/PILOTO: publicar API e hooks atualizados, sincronizar pelo Portal, confiar no workspace e abrir uma nova conversa no Kiro. Comprovar pergunta com ID real e, apos resposta humana, contexto e leitura real do Jira. Esta sessao continua sem harness: nao executa ma-hooks nem chama a API do orquestrador.

Fontes: [schema e transporte dos hooks](https://kiro.dev/docs/hooks/), [SessionStart por superficie](https://kiro.dev/docs/hooks/types/) e [stdout como contexto](https://kiro.dev/docs/hooks/actions/).

## Centralizacao dos cinco hooks na API - 2026-11-07

O Kiro criou cinco arquivos somente no workspace, com caminho absoluto desta maquina e timeout dentro de `action`. A simulacao com `kiro-test-session` validou a resposta do binario, sem comprovar um evento nativo real. Esses arquivos locais nao sao a fonte da solucao e nao serao versionados como configuracao manual.

- [x] Implementar no backend `KiroHookConfigRenderer`: SessionStart, UserPromptSubmit, PreToolUse, PostToolUse e Stop. A familia `mcp-config`, executada pela API, deriva os cinco arquivos em `.kiro/hooks/` a cada inspecao/sincronizacao. Todos usam caminhos relativos, stdin original e timeout no nivel do hook. Nao ha rota nova, credencial no arquivo ou cadastro manual por maquina.
- [x] Reutilizar o plano de guards e a politica de harness existentes no novo comando `kiro-event`. Contexto e avisos saem como texto nativo; PreToolUse entrega bloqueio por codigo de saida e Stop usa a decisao de continuacao V3. Sem ID original nao ha despacho. Antes da resposta ou com harness desligado, a politica existente impede os demais hooks e a telemetria.
- [x] Impedir despacho duplicado dos hooks do workspace em processos lancados pelo Portal; o perfil do Portal mantem seus controles. Aceitar na conferencia previa somente as definicoes geradas exatas, preservando o diagnostico de hooks adicionais/alterados.
- [x] Adotar os cinco nomes de arquivo criados pelo Kiro para que a sincronizacao substitua os comandos locais. Se a definicao anterior `peoplebudget-session-start.json` existir, projeta-la sem hooks ativos para evitar dois SessionStart. Hooks pessoais com outros nomes sao preservados. `.kiro/hooks/` fica ignorado pelo Git como projecao; a fonte e o backend do repositorio.
- [x] VALIDACAO: 869 testes de hooks e 212 testes de catalogo/sincronizacao/Kiro aprovados (1.081 no total, zero falhas/ignorados). Cobrem os cinco eventos, formato de saida, adocao dos ajustes locais pela sincronizacao, ausencia de divergencia, preservacao de hooks pessoais, definicao anterior sem segundo SessionStart e Portal sem despacho duplicado. Evidencias locais: logs/kiro-managed-hooks-tests.log e logs/kiro-managed-sync-tests.log. Compilacao aprovada nessas suites; teste de conversa real permanece pendente.
- [ ] PUBLICACAO/PILOTO: publicar a API e o binario dos hooks, sincronizar pelo Portal e comprovar os eventos em conversa real do Kiro com workspace confiavel. O pedido atual nao acionou harness, API ou comandos do ma-hooks nesta sessao.

Fontes versionaveis: [renderizador](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/KiroHookConfigRenderer.cs), [familia da sincronizacao](../../src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/McpConfigCatalogSyncFamily.cs) e [adaptador dos eventos](../../src/backend/PeopleBudget.Orchestrator.Hooks/Infrastructure/Harness/KiroHookEventCommand.cs). Nenhuma edicao manual de `.kiro/` e necessaria para distribuir a solucao.

## Habilitacao e reversao no ambiente

1. API, RAG e Worker recompilados e os quatro servicos locais reiniciados nesta revisao; atualizar tambem os hooks publicados antes do piloto completo. A migration 1.99.0 ja foi aplicada no banco workflow-ai desta maquina; para outros ambientes, aplicar pelo procedimento existente. Nao registrar endpoint de inferencia OpenAI para Kiro.
2. Em Configuracao pessoal > IA & Integracoes, selecionar Kiro em Adicionar provedor ao meu perfil e clicar Habilitar provedor (administrador). Para perfil restrito, o administrador libera primeiro pela gestao do usuario. Em Configurar, salvar a Chave de automacao da CLI quando aplicavel. Em Ambiente > Kiro CLI, informar o caminho absoluto do kiro-cli.exe no host executor e salvar. O atalho Configurar caminho em Ambiente fecha o painel e leva a essa secao. A sessao de login instalada pode ter precedencia sobre a chave. Testar conexao e uma acao explicita do usuario.
3. Rodar a Sincronizacao do Ambiente e conferir a entrada unica peoplebudget em .kiro/settings/mcp.json. Configuracoes divergentes devem ser revisadas, nunca apagadas automaticamente pelo adaptador.
4. Exercitar uma atividade de baixo impacto no canal local, incluindo ferramenta MCP, aprovacao do plan.md, handoff, falha e cancelamento em curso. Repetir no host do Worker remoto antes de libera-lo; configurar gateway alcancavel daquele host.
5. Para reverter a disponibilidade, desabilitar o provedor para novas escolhas e novas execucoes, preservando cadastro, historico, credenciais e sessoes existentes. Nao executar Down destrutivo da migration nem trocar a LLM de uma atividade em curso automaticamente.

Limitacoes conhecidas: sem API direta homologada; autenticacao exclusiva pela chave ainda nao comprovada; sem piloto de workflow/gateway real; recuperacao de vinculo comprovada em outro processo do adaptador, mas ciclo completo do servico remoto ainda sem host para prova; creditos retornados pelo adaptador ainda sem homologacao de exibicao/persistencia no Portal. Essas pendencias permanecem abertas nos criterios de aceite acima.
