using MongoDB.Bson;
using MongoDB.Driver;
using PeopleBudget.Orchestrator.Migrations.Core;

namespace PeopleBudget.Orchestrator.Migrations.Scripts;

/// <summary>
/// Tools do servidor <c>playwright</c>: o que faz, quando e usada e exemplo, em portugues.
///
/// A M029 cobriu as tools da carga inicial e as do servidor <c>orchestrator</c>. As 25 tools do
/// <c>playwright</c> entram no catalogo quando o servidor e ativado no Portal e ficavam na tela de
/// Tools como "nao cadastrado". Mesma regra da M029: idempotente, so escreve na tool que ainda nao
/// tem <c>whenToUse</c> (o que alguem editou na tela fica) e so troca o nome de exibicao quando ele
/// ainda e igual ao identificador. O texto original continua em <c>mcp_servers.tools[].description</c>,
/// que e o que o agente recebe.
/// </summary>
public class M030_PlaywrightToolUsageGuide : IMigration
{
  public string Version => "1.29.0";
  public string Name => "Tools: o que faz, quando e usada e exemplo das tools do Playwright";

  private sealed record ToolGuide(string Name, string DisplayName, string Content, string WhenToUse, string Example);

  private static readonly ToolGuide[] Guides =
  [
    new("browser_navigate",
      "Abrir URL no navegador",
      "Abre uma URL na aba atual do navegador controlado pelo Playwright e espera a página carregar.",
      "No início de um teste ou de uma evidência na interface: é o primeiro passo para chegar à tela que será exercitada.",
      "O agente abre http://localhost:4200 para chegar ao login do PeopleBudget antes de testar a tela de simulação."),
    new("browser_navigate_back",
      "Voltar no histórico",
      "Volta para a página anterior do histórico da aba, como o botão Voltar do navegador.",
      "Quando o teste precisa conferir que a navegação de volta preserva o estado da tela anterior.",
      "Depois de abrir o detalhe de uma simulação, o agente volta e confere que a lista mantém o filtro de ciclo."),
    new("browser_snapshot",
      "Retrato de acessibilidade da página",
      "Captura a árvore de acessibilidade da página: cada elemento com papel, texto e uma referência (ref) que as outras tools usam para clicar, digitar ou selecionar. É mais confiável que a captura de tela para agir na página.",
      "Antes de qualquer interação e depois de cada ação que muda a tela, para saber o que está visível e obter a ref do elemento.",
      "O agente tira o retrato da tela de Ciclos, acha o botão \"Novo ciclo\" e usa a ref dele no browser_click."),
    new("browser_find",
      "Buscar texto no retrato da página",
      "Procura um texto ou expressão regular no retrato de acessibilidade da página atual e devolve só os trechos que casam, sem trazer a árvore inteira.",
      "Em telas grandes, quando o agente procura um elemento ou mensagem específica e o retrato completo gastaria contexto demais.",
      "Na grade de colaboradores, o agente busca \"Matrícula 001234\" para achar a linha certa e a ref da ação dela."),
    new("browser_click",
      "Clicar em elemento",
      "Clica num elemento da página pela ref do retrato de acessibilidade; aceita clique duplo, botão direito e teclas modificadoras.",
      "Para acionar botões, links, abas, itens de menu e caixas de seleção durante um teste na interface.",
      "O agente clica em Planejamento > Simulação no menu lateral usando a ref obtida no browser_snapshot."),
    new("browser_type",
      "Digitar em campo",
      "Digita um texto num campo editável identificado pela ref; pode digitar devagar, caractere a caractere, e enviar Enter no final.",
      "Para preencher um campo por vez, principalmente os que reagem à digitação (busca, autocompletar, máscara).",
      "No filtro da lista de empresas, o agente digita \"T1\" e envia Enter para filtrar pelo código."),
    new("browser_fill_form",
      "Preencher formulário",
      "Preenche vários campos de um formulário numa chamada só: texto, caixa de seleção, opção de lista e botão de rádio, cada um pela ref.",
      "Quando o teste precisa preencher um formulário inteiro; evita uma chamada de browser_type por campo.",
      "No cadastro de ciclo, o agente preenche nome, ano, data de início e tipo numa única chamada e depois clica em Salvar."),
    new("browser_select_option",
      "Selecionar opção em lista",
      "Seleciona uma ou mais opções num elemento de lista (select) identificado pela ref.",
      "Para escolher valores em listas suspensas nativas durante o teste.",
      "O agente seleciona o ciclo \"Orçamento 2027\" na lista de ciclos antes de abrir as simulações."),
    new("browser_hover",
      "Passar o mouse sobre elemento",
      "Posiciona o mouse sobre um elemento pela ref, disparando dicas (tooltip), menus suspensos e estados de hover.",
      "Quando a informação ou a ação só aparece com o mouse em cima: tooltip de ajuda, menu de ações da linha.",
      "O agente passa o mouse sobre o ícone de alerta da simulação para ler o motivo que aparece no tooltip."),
    new("browser_drag",
      "Arrastar e soltar",
      "Arrasta um elemento e solta sobre outro, ambos identificados por ref.",
      "Para testar telas que reordenam itens ou movem cartões arrastando.",
      "O agente arrasta a coluna \"Centro de custo\" para a primeira posição da grade e confere a nova ordem."),
    new("browser_drop",
      "Soltar arquivo ou dado em elemento",
      "Solta arquivos ou dados com tipo MIME sobre um elemento, como se tivessem sido arrastados de fora da página.",
      "Para testar áreas de upload por arrastar e soltar, que não têm um campo de arquivo comum.",
      "O agente solta a planilha de carga de colaboradores na área \"Arraste o arquivo aqui\" da importação."),
    new("browser_file_upload",
      "Enviar arquivo",
      "Envia um ou mais arquivos para o seletor de arquivos que a página abriu.",
      "Logo depois de clicar num botão que abre o seletor de arquivos, para completar uma importação no teste.",
      "Após clicar em Importar, o agente envia o arquivo dataload-dev.xlsx para testar a carga automática."),
    new("browser_press_key",
      "Pressionar tecla",
      "Pressiona uma tecla ou combinação no teclado (Enter, Escape, Tab, setas, Control+A).",
      "Para testar atalhos, navegação por teclado e o fechamento de diálogos com Escape.",
      "Com o modal de confirmação aberto, o agente pressiona Escape e confere que nada foi gravado."),
    new("browser_handle_dialog",
      "Responder diálogo do navegador",
      "Aceita ou recusa um diálogo nativo do navegador (alert, confirm, prompt), com texto opcional para o prompt.",
      "Quando a ação dispara um diálogo nativo que bloqueia a página até ser respondido.",
      "Ao excluir uma simulação aparece um confirm: o agente aceita e confere que ela saiu da lista."),
    new("browser_wait_for",
      "Esperar texto ou tempo",
      "Espera um texto aparecer, um texto sumir ou um tempo passar.",
      "Depois de uma ação assíncrona (cálculo, importação, carregamento de grade) antes de conferir o resultado.",
      "Depois de clicar em Calcular, o agente espera aparecer \"Cálculo concluído\" antes de ler os totais."),
    new("browser_take_screenshot",
      "Capturar tela",
      "Salva uma imagem da página ou de um elemento. Serve como evidência; para agir na página, o retrato de acessibilidade é o indicado.",
      "Para anexar evidência visual ao teste ou ao relatório da ISSUE.",
      "Ao fim do cenário, o agente captura a tela com a mensagem de erro corrigida para a evidência da DRHOPERACAO-691."),
    new("browser_console_messages",
      "Mensagens do console",
      "Devolve as mensagens do console do navegador (erros, avisos, logs) desde que a página carregou.",
      "Para investigar uma tela que falha sem mensagem visível, ou conferir que o fluxo não gerou erro no console.",
      "A grade não carrega: o agente lê o console e encontra o erro de JavaScript que aponta o componente quebrado."),
    new("browser_network_requests",
      "Lista de requisições de rede",
      "Lista numerada das requisições de rede feitas desde o carregamento da página, com método, URL e status.",
      "Para ver quais chamadas à API a tela fez e qual falhou, sem abrir as ferramentas do desenvolvedor.",
      "Ao salvar o ciclo, o agente lista as requisições e vê o POST /api/budget-cycles devolvendo 400."),
    new("browser_network_request",
      "Detalhe de uma requisição",
      "Traz os detalhes completos de uma requisição da lista (cabeçalhos e corpo de envio e de resposta), ou só uma parte deles.",
      "Depois do browser_network_requests, para ler o corpo da resposta que explica o erro.",
      "O agente abre a requisição 12 e lê no corpo da resposta a mensagem de validação que a tela não mostrou."),
    new("browser_evaluate",
      "Executar JavaScript na página",
      "Avalia uma expressão JavaScript no contexto da página ou de um elemento e devolve o resultado.",
      "Para ler um estado que não aparece na tela (valor de variável, atributo, armazenamento local) durante a investigação.",
      "O agente lê localStorage.getItem('tenant') para confirmar em qual tenant a sessão de teste está."),
    new("browser_run_code_unsafe",
      "Executar código Playwright",
      "Executa um trecho de código Playwright no processo do servidor. É inseguro: roda JavaScript arbitrário fora da página e deve ser usado só quando nenhuma outra tool resolve.",
      "Em último caso, para uma sequência que as tools separadas não cobrem, sempre em ambiente de teste.",
      "O agente precisa interceptar a rota /api/simulations para simular uma resposta lenta e roda o trecho com page.route."),
    new("browser_emulate_media",
      "Emular mídia CSS",
      "Emula recursos de mídia CSS da página, como o esquema de cores claro ou escuro e a mídia de impressão.",
      "Para testar a tela nos temas claro e escuro ou conferir o layout de impressão.",
      "O agente troca para o esquema escuro e captura a tela para conferir o contraste do painel de simulação."),
    new("browser_resize",
      "Redimensionar janela",
      "Muda a largura e a altura da janela do navegador.",
      "Para testar o comportamento responsivo da tela em tamanhos de notebook, tablet ou celular.",
      "O agente reduz a janela para 1280x720 e confere que a grade de colaboradores ganha rolagem em vez de cortar colunas."),
    new("browser_tabs",
      "Gerenciar abas",
      "Lista, abre, fecha ou seleciona abas do navegador.",
      "Quando a ação abre outra aba (relatório, link externo) e o teste precisa continuar nela ou voltar à original.",
      "O relatório de simulação abre em nova aba: o agente seleciona a aba nova, confere o conteúdo e volta à primeira."),
    new("browser_close",
      "Fechar página",
      "Fecha a página atual do navegador.",
      "Ao final do teste, para liberar o navegador e não deixar sessão aberta.",
      "Depois de capturar a evidência do último cenário, o agente fecha a página."),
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
      ? "  [SKIP] nenhuma tool do Playwright sem guia de uso."
      : $"  [OK] {described} tool(s) do Playwright com o que faz, quando é usada e exemplo; {renamed} nome(s) de exibição trocado(s).");
  }

  public async Task DownAsync(IMongoMigrationContext context)
  {
    var tools = context.Database.GetCollection<BsonDocument>("tools");
    var names = Guides.Select(g => g.Name).ToList();
    var result = await tools.UpdateManyAsync(
      Builders<BsonDocument>.Filter.In("name", names),
      Builders<BsonDocument>.Update.Unset("whenToUse").Unset("example"));
    Console.WriteLine(
      $"  [OK] whenToUse e example removidos de {result.ModifiedCount} tool(s) do Playwright; o content em português fica "
      + "(o texto original do servidor continua em mcp_servers.tools[].description).");
  }
}
