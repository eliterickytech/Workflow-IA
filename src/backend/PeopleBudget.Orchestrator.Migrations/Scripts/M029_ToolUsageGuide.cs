using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Tools: o que faz, quando e usada e um exemplo, em portugues, no proprio cadastro.
///
/// A tela de Tools passou a mostrar, por tool, o que ela faz, quando e usada, um exemplo e quem a
/// usa. O cadastro so tinha o nome e a descricao que o servidor MCP anuncia no <c>tools/list</c>:
/// em ingles, as vezes um manual de 40 mil caracteres (<c>open_drawio_xml</c>), as vezes uma linha
/// que repete o nome. <c>tools</c> ganha <c>whenToUse</c> e <c>example</c>, e o <c>content</c> das
/// tools conhecidas vira um resumo em portugues. O texto original continua no servidor
/// (<c>mcp_servers.tools[].description</c>), que e o que o agente recebe; o catalogo <c>tools</c>
/// so serve a tela e a atribuicao.
///
/// <para>Cobre as tools da carga inicial e as tools proprias do servidor <c>orchestrator</c>, que a
/// ativacao no Portal grava no catalogo. Tool que nao esta no banco e ignorada. Idempotente: so
/// escreve na tool que ainda nao tem <c>whenToUse</c>, entao o que alguem ja editou na tela fica.
/// O nome de exibicao so muda quando ainda e igual ao identificador.</para>
/// </summary>
public class M029_ToolUsageGuide : IMigration
{
  public string Version => "1.28.0";
  public string Name => "Tools: o que faz, quando e usada e exemplo em portugues no cadastro";

  private sealed record ToolGuide(string Name, string DisplayName, string Content, string WhenToUse, string Example);

  private static readonly ToolGuide[] Guides =
  [
    new("orchestrator_db_read",
      "Leitura do banco do orquestrador",
      "Lê o MongoDB do orquestrador sem escrever nada: lista as coleções, consulta documentos com filtro, projeção e limite (padrão 20, teto 100) e conta documentos. As coleções users, api_keys e secrets ficam bloqueadas e nem aparecem na listagem. É o nome agregado das três tools orchestrator_db_read_list_collections, _find e _count.",
      "Quando o agente precisa de um dado do cadastro do orquestrador (agente, skill, workflow, execução, servidor MCP) para responder ou decidir, em vez de pedir a alguém ou escrever um script de consulta.",
      "Para saber quais skills o WorkflowOrchestrator tem, o agente consulta a coleção agents com o filtro {\"name\":\"WorkflowOrchestrator\"} e a projeção {\"name\":1,\"skills\":1}."),
    new("orchestrator_db_read_list_collections",
      "Coleções do banco do orquestrador",
      "Lista, em ordem alfabética, as coleções do MongoDB do orquestrador que podem ser lidas. users, api_keys e secrets não aparecem.",
      "No começo de uma investigação no cadastro, para descobrir em qual coleção o dado está antes de consultar.",
      "O agente quer ver os eventos de hook e não sabe o nome da coleção: a listagem mostra hook_events."),
    new("orchestrator_db_read_find",
      "Consulta no banco do orquestrador",
      "Busca documentos de uma coleção permitida do orquestrador, com filtro e projeção em JSON e limite de 1 a 100 (padrão 20). Coleção bloqueada é recusada.",
      "Quando o agente precisa ler registros específicos do cadastro: a configuração de um agente, os steps de um workflow, o estado de uma execução.",
      "collection = workflows, filterJson = {\"isActive\":true}, projectionJson = {\"name\":1,\"steps.agentName\":1}: devolve os workflows ativos e os agentes de cada step."),
    new("orchestrator_db_read_count",
      "Contagem no banco do orquestrador",
      "Conta os documentos de uma coleção permitida do orquestrador, com filtro opcional em JSON, sem trazer os documentos.",
      "Quando a pergunta é de quantidade e trazer os documentos só gastaria contexto.",
      "Quantas execuções falharam: collection = executions, filterJson = {\"status\":\"Failed\"}."),

    new("workflow_api",
      "Tracking de workflow",
      "Opera o tracking das execuções de workflow no orquestrador: iniciar tracking, registrar a saída de um step, aprovar ou reprovar um step, concluir ou falhar a execução, buscar uma execução e listar execuções. É o nome agregado das sete tools workflow_api_*. Quem conduz o workflow é o MAF, que grava cada step sozinho; a tool não substitui o motor.",
      "Quando um agente ou a sessão do operador precisa consultar o andamento de uma execução ou agir sobre ela (aprovar um gate, encerrar com falha) sem montar chamada REST com token na mão.",
      "Na sessão do terminal, o operador pergunta como está a atividade: a tool lista as execuções da atividade e traz a do momento com os steps e o status."),
    new("workflow_api_start_tracking",
      "Iniciar tracking de execução",
      "Abre o tracking de uma execução de workflow com sprint e atividade obrigatórios e contexto, projetos e usuário opcionais. Dentro de um agente do MAF, a execução, o contexto, o usuário e os projetos vêm da execução em andamento quando não são informados.",
      "No início de uma execução que ainda não tem registro no orquestrador.",
      "sprint = 22, activity = DRHOPERACAO-558, context = backend: a execução nasce no Portal e passa a receber os steps."),
    new("workflow_api_record_step",
      "Registrar saída de step",
      "Grava a saída de um step da execução: agente, ordem (aceita decimal, como 1.11), texto de saída e, opcionalmente, tokens e custo.",
      "Fora do MAF, quando um step precisa ficar registrado na execução. Dentro do MAF o próprio motor grava cada step.",
      "executionId = <id>, agentName = Product Owner, stepOrder = 1, output = resumo do refinamento."),
    new("workflow_api_approve_step",
      "Aprovar ou reprovar step",
      "Decide o gate de um step: aprova ou reprova, com feedback opcional que volta para o agente.",
      "Quando um step está aguardando aprovação e a pessoa decide pela sessão em vez de pelo Portal.",
      "O step 4 aguarda aprovação: approved = false, feedback = \"faltou o teste do cenário de cancelamento\"."),
    new("workflow_api_complete_execution",
      "Concluir execução",
      "Marca a execução como concluída.",
      "Ao final de uma execução cujos steps terminaram e que não foi fechada pelo motor.",
      "Todos os steps aprovados: executionId = <id> fecha a execução como concluída."),
    new("workflow_api_fail_execution",
      "Falhar execução",
      "Marca a execução como falha e grava o motivo.",
      "Quando a execução não tem como continuar e precisa sair do estado em andamento com o motivo registrado.",
      "O repositório da ISSUE não existe mais: reason = \"repositório removido do Azure DevOps\"."),
    new("workflow_api_get_execution",
      "Buscar execução",
      "Traz uma execução pelo id, com status e steps.",
      "Para conferir onde uma execução parou antes de agir sobre ela.",
      "executionId = <id>: mostra que o step 3 falhou e o step 4 não começou."),
    new("workflow_api_list_executions",
      "Listar execuções",
      "Lista execuções filtrando por sprint, atividade, projeto, agente, status, workflow e período (fromIso e toIso).",
      "Para achar a execução certa quando só se conhece a ISSUE, o sprint ou o período.",
      "activity = DRHOPERACAO-558: devolve as execuções dessa atividade, da mais recente para a mais antiga."),

    new("jira_get_issue",
      "Buscar issue do Jira",
      "Busca uma issue do Jira pela chave e devolve chave, resumo, descrição, sprint, status e story points. Usa a credencial do Jira do usuário autenticado.",
      "Ao começar a trabalhar numa ISSUE, para ler o pedido direto do Jira em vez de depender do que foi colado no chat.",
      "issueKey = DRHCALCORC-3901: traz o resumo, a descrição e o sprint da issue."),
    new("jira_search_issues",
      "Buscar issues do Jira por JQL",
      "Executa uma consulta JQL no Jira e devolve a lista com chave, resumo e status, até 100 itens (padrão 20).",
      "Quando é preciso achar issues por critério: do sprint, de um responsável, em um status.",
      "jql = project = DRHCALCORC AND status = \"In Progress\": lista o que está em andamento no projeto."),
    new("jira_create_comment",
      "Comentar issue do Jira",
      "Adiciona um comentário a uma issue do Jira em nome do usuário autenticado e devolve o id e a data do comentário.",
      "Para registrar na issue o resultado de uma etapa: análise, plano, link do PR.",
      "issueKey = DRHOPERACAO-558, body = \"PR aberto: <link>. Aguardando revisão.\""),

    new("product_db_list_collections",
      "Coleções da base do produto",
      "Lista as coleções da base do produto (tenant). Sem informar a base, usa o tenant padrão.",
      "No modo Base de dados do Pergunte para IA, para descobrir em qual coleção está o dado de negócio.",
      "Pergunta sobre empresas: a listagem mostra a coleção Employer."),
    new("product_db_find",
      "Consulta na base do produto",
      "Consulta documentos de uma coleção do produto, com filtro, projeção e ordenação em JSON e limite (padrão 20, teto 200). A saída traz a consulta executada, inclusive em mongosh, para quem quiser conferir.",
      "Quando a resposta depende de registros do produto. Quase toda pergunta de negócio pede o filtro {\"Active\":true}: Active é exclusão lógica e sem ele entram registros excluídos.",
      "As 5 empresas criadas por último: collection = Employer, filterJson = {\"Active\":true}, sortJson = {\"DateCreated\":-1}, limit = 5."),
    new("product_db_count",
      "Contagem na base do produto",
      "Conta documentos de uma coleção do produto com filtro opcional e devolve também a consulta executada.",
      "Em perguntas do tipo \"quantos X ativos\", com o filtro {\"Active\":true}.",
      "Quantas empresas ativas: collection = Employer, filterJson = {\"Active\":true}. Sem o filtro o número inclui as excluídas."),
    new("product_db_aggregate",
      "Agregação na base do produto",
      "Executa um pipeline de agregação de leitura ($match, $lookup, $group e afins). $out, $merge e $function são recusados antes de tocar o banco, e um $limit (até 200) é garantido no fim.",
      "Quando a pergunta junta coleções ou totaliza por grupo, o que find e count não fazem.",
      "Funcionários ativos por empresa: collection = Employee, pipeline com $match {\"Active\":true} e $group por EmployerId."),
    new("product_db_explain",
      "Plano de execução de consulta",
      "Mostra o plano de execução de uma consulta sem trazer os dados: se varreu a coleção (COLLSCAN) ou usou índice (IXSCAN), quantos documentos examinou e quantos devolveu.",
      "Antes de recomendar um índice ou dizer que uma consulta é lenta: sem o plano, a recomendação é chute.",
      "A busca de funcionários por CPF demora: o explain mostra COLLSCAN em 818 mil documentos, o que justifica um índice em CPF."),
    new("product_db_indexes",
      "Índices de coleção do produto",
      "Lista os índices de uma coleção do produto e quantas vezes cada um foi usado.",
      "Para achar índice que nunca é usado (custa escrita e espaço sem acelerar leitura) ou confirmar que o índice esperado existe.",
      "A coleção Employee tem um índice com zero acessos desde o último restart: candidato a remoção."),
    new("product_db_stats",
      "Volume de coleção do produto",
      "Mostra o volume e o tamanho de uma coleção do produto.",
      "Antes de otimizar uma consulta: a mesma consulta é irrelevante em 9 documentos e derruba a resposta em 818 mil.",
      "Antes de propor índice na coleção de lançamentos, o agente confere que ela tem milhões de documentos."),

    new("microsoft_docs_search",
      "Busca na documentação Microsoft",
      "Pesquisa a documentação oficial da Microsoft (Microsoft Learn: Azure, .NET, Microsoft 365 e outros) e devolve até 10 trechos de até 500 tokens, cada um com título, URL e o excerto.",
      "Antes de responder ou implementar algo que depende de produto, SDK ou serviço Microsoft/Azure, para basear a resposta na fonte oficial e atual em vez da memória do modelo.",
      "Para configurar retry no SDK do Azure Service Bus em .NET, o agente busca \"Service Bus retry policy .NET\" e recebe os trechos com link para o Learn."),
    new("microsoft_docs_fetch",
      "Página completa do Microsoft Learn",
      "Baixa uma página de documentação do domínio microsoft.com e devolve em markdown, com títulos, blocos de código, tabelas e links. Não aceita PDF, DOCX nem imagem.",
      "Depois da busca na documentação, quando um resultado é relevante mas o trecho veio cortado: tutorial passo a passo, pré-requisitos, seção de solução de problemas.",
      "A busca trouxe a página de identidade gerenciada do App Service: o agente baixa a página inteira para seguir todos os passos."),
    new("microsoft_code_sample_search",
      "Exemplos de código Microsoft",
      "Busca exemplos de código oficiais no Microsoft Learn, com filtro opcional de linguagem (csharp, javascript, typescript, python, powershell, azurecli, sql, kusto e outras).",
      "Ao gerar código que usa produto ou SDK Microsoft/Azure, para partir do exemplo atual da documentação e não de uma API que pode ter mudado.",
      "\"BlobContainerClient upload stream\" com language = csharp devolve o exemplo atual de upload no Azure.Storage.Blobs."),

    new("create_diagram",
      "Criar diagrama draw.io",
      "Cria um diagrama novo no formato .drawio, que continua editável no draw.io.",
      "Ao documentar arquitetura, fluxo ou modelo de dados quando o resultado precisa ser editado depois, e não uma imagem fixa.",
      "O agente cria o diagrama dos serviços envolvidos no processamento de um lote para anexar ao plano da ISSUE."),
    new("open_diagram",
      "Abrir diagrama draw.io",
      "Abre um arquivo .drawio que já existe para ver ou continuar a edição.",
      "Quando o diagrama já existe e precisa ser revisado ou atualizado, em vez de começar outro.",
      "O desenho de arquitetura do repositório mudou: o agente abre o .drawio atual para incluir o serviço novo."),
    new("import_csv",
      "Diagrama a partir de CSV",
      "Gera um diagrama a partir de dados em CSV, no formato de importação do draw.io.",
      "Quando os dados já estão em tabela, como organograma ou lista de dependências, e desenhar à mão seria repetitivo.",
      "Uma planilha de times e líderes vira um organograma."),
    new("import_mermaid",
      "Diagrama a partir de Mermaid",
      "Converte um diagrama escrito em Mermaid para o draw.io.",
      "Quando o fluxo já está em Mermaid (num .md, por exemplo) e precisa virar um diagrama editável no draw.io.",
      "O fluxograma em Mermaid da spec da ISSUE vira um .drawio para o time ajustar o layout."),
    new("fetch_diagram",
      "Diagrama a partir de URL",
      "Busca um diagrama publicado numa URL para abrir no draw.io.",
      "Quando o diagrama de referência está publicado (wiki, repositório) e não no disco.",
      "O agente traz o diagrama de arquitetura publicado na wiki para comparar com o que a ISSUE muda."),
    new("open_drawio_xml",
      "Abrir draw.io com XML",
      "Abre o editor do draw.io com um diagrama descrito em XML do draw.io (mxGraph). O servidor anuncia junto um guia longo de estilos, rotas, contêineres e camadas para gerar o XML.",
      "Para criar ou editar um diagrama com controle total da estrutura: nós, ligações, raias e contêineres.",
      "O agente gera o XML de um diagrama com uma raia por sistema (Portal, API, Worker) e abre no editor para revisão."),
    new("open_drawio_csv",
      "Abrir draw.io com CSV",
      "Abre o editor do draw.io com um diagrama gerado de dados CSV, no formato de importação do draw.io (organogramas, fluxogramas).",
      "Quando a estrutura vem de dados tabulares e o resultado deve abrir direto no editor.",
      "A lista de squads e membros exportada do Portal abre como organograma no editor."),
    new("open_drawio_mermaid",
      "Abrir draw.io com Mermaid",
      "Abre o editor do draw.io com um diagrama gerado de sintaxe Mermaid: fluxograma, sequência, classe, estado, entidade-relacionamento e outros.",
      "Quando escrever o diagrama em Mermaid é mais rápido que montar o XML e o resultado precisa abrir no editor.",
      "Um sequenceDiagram da chamada Portal → API → Worker abre no draw.io para ajuste fino."),
    new("list_pages",
      "Páginas de um .drawio",
      "Lista as páginas de um arquivo .drawio local (índice, id, nome e tamanho aproximado) sem carregar o conteúdo.",
      "Antes de ler ou alterar um arquivo grande com várias páginas, para carregar só a página necessária.",
      "O arquivo de arquitetura tem 6 páginas: a listagem mostra que a de integração é a página 3."),
    new("get_page",
      "Ler página de um .drawio",
      "Lê uma página de um arquivo .drawio local e devolve o XML mxGraphModel dela, já descomprimido.",
      "Para analisar ou editar uma página específica sem carregar o arquivo inteiro.",
      "O agente lê a página 3 para conferir quais serviços chamam a API de lotes."),
    new("set_page",
      "Gravar página de um .drawio",
      "Substitui o conteúdo de uma página de um arquivo .drawio local por um XML novo, sem mexer nas outras páginas e mantendo a compressão original da página.",
      "Para atualizar uma página de um diagrama existente depois de ler e editar o XML dela.",
      "Depois de incluir o serviço novo no XML da página 3, o agente grava só essa página de volta no arquivo."),
    new("search_shapes",
      "Buscar formas do draw.io",
      "Busca na biblioteca de formas do draw.io por palavra-chave e devolve as formas com o estilo exato, dimensões e título.",
      "Só para diagramas com ícones de domínio ou de marca: nuvem, rede, Kubernetes, BPMN, Cisco. Fluxograma, UML, ER e organograma usam formas básicas e não precisam da busca.",
      "Num diagrama de infraestrutura Azure, o agente busca \"azure app service\" e usa o estilo devolvido no nó."),

    new("convert_to_markdown",
      "Converter documento em markdown",
      "Converte em markdown um recurso indicado por URI http:, https:, file: ou data: (páginas web e documentos como PDF, Word, Excel e PowerPoint), pelo MarkItDown.",
      "Quando o agente precisa ler o conteúdo de um documento ou página que não é texto puro, para trabalhar com ele no contexto.",
      "A regra de negócio veio num PDF anexado à ISSUE: o agente converte o arquivo em markdown e lê as seções que importam."),
  ];

  public async Task UpAsync(IMongoMigrationContext context)
  {
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    var filter = Builders<BsonDocument>.Filter;

    var notDescribed = filter.Or(
      filter.Exists("whenToUse", false),
      filter.Eq("whenToUse", BsonNull.Value),
      filter.Eq("whenToUse", string.Empty));

    var described = 0;
    var renamed = 0;
    foreach (var guide in Guides)
    {
      var result = await tools.UpdateManyAsync(
        filter.And(filter.Eq("name", guide.Name), notDescribed),
        Builders<BsonDocument>.Update
          .Set("content", guide.Content)
          .Set("whenToUse", guide.WhenToUse)
          .Set("example", guide.Example)
          .Set("updatedAt", DateTime.UtcNow));
      described += (int)result.ModifiedCount;

      var rename = await tools.UpdateManyAsync(
        filter.And(filter.Eq("name", guide.Name), filter.Eq("displayName", guide.Name)),
        Builders<BsonDocument>.Update.Set("displayName", guide.DisplayName));
      renamed += (int)rename.ModifiedCount;
    }

    Console.WriteLine(described == 0
      ? "  [SKIP] nenhuma tool sem guia de uso."
      : $"  [OK] {described} tool(s) com o que faz, quando é usada e exemplo; {renamed} nome(s) de exibição trocado(s) pelo rótulo em português.");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    var names = Guides.Select(g => g.Name).ToList();
    var result = await tools.UpdateManyAsync(
      Builders<BsonDocument>.Filter.In("name", names),
      Builders<BsonDocument>.Update.Unset("whenToUse").Unset("example"));
    Console.WriteLine(
      $"  [OK] whenToUse e example removidos de {result.ModifiedCount} tool(s); o content em português fica "
      + "(o texto original do servidor continua em mcp_servers.tools[].description).");
  }
}
