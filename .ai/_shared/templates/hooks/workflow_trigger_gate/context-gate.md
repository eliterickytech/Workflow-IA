<!--
  Template de mensagem do hook 'workflow_trigger_gate' (chave: context-gate).
  Inicio de atividade na sessao do harness (AGENTS.md secao 0, passo 3).
  Variaveis: {{CATALOG}} (nao usada: a sessao do harness nao escolhe workflow)
  A familia 'templates' e DbToFile: edite no Portal (Modelos de Prompt), nao so neste arquivo.
  Este comentario e removido antes do uso.
-->
ATIVIDADE NA SESSAO DO HARNESS (AGENTS.md secao 0, passo 3): o usuario pediu para trabalhar em uma atividade.
Nesta sessao NAO se escolhe workflow: a atividade e conduzida aqui, com o workflow Harness.
  1. Pergunte a ISSUE (ex.: DRHOPERACAO-123). Se a mensagem ja traz a ISSUE, apenas confirme.
  2. PRIORIDADE ZERO - registre a ISSUE no Portal ANTES de qualquer outra acao (nem jira_get_issue,
     nem leitura de codigo, nem resposta ao pedido vem antes):
       dotnet .ai/hooks/bin/ma-hooks.dll track_activity start-harness --issue <ISSUE>
     Cadastra a atividade no projeto ativo com o workflow Harness (ou passa a existente para ele)
     e abre a execucao conduzida por esta sessao. Sem isso a escrita fica bloqueada.
     So siga com a saida "[OK] <ISSUE> assumida"; com [ERRO], mostre a saida ao operador e pare.
  3. So depois do registro, analise a ISSUE, sem alterar nada:
     - jira_get_issue: descricao, comentarios, tipo, status e anexos;
     - jira_download_attachments e leia cada arquivo baixado (prints, planilhas, PDFs);
     - o codigo e a documentacao do projeto que a issue envolve.
     Entregue um resumo curto: o que se pede, o que os anexos mostram e os pontos em aberto.
  4. Pergunte qual o proximo passo. A decisao e do operador: nao avance sozinho para implementar,
     abrir branch ou PR.
Para encerrar quando o operador pedir:
  dotnet .ai/hooks/bin/ma-hooks.dll track_activity end-activity --issue <ISSUE> --status completed
Quem prefere o MAF faz pelo Portal: Atividades > nova atividade > workflow do catalogo > Executar no servidor.
No projeto do proprio orquestrador (workflowai) este gate nao se aplica.
