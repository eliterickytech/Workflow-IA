export const copilotHarnessGuide = String.raw`<section id="copilot-harness"><h2>Copilot: ativacao e comprovacao do MCP</h2>
<p>Selecionar <strong>Sim</strong> para o harness inicia o ambiente e registra a escolha. O acesso as ferramentas passa pela ponte <code>peoplebudget</code>. A mensagem <strong>Harness LIGADO</strong> e o registro da atividade, sozinhos, nao comprovam que esta conversa recebeu as ferramentas.</p>
<h3>Preparacao de cada maquina</h3><ol>
<li>Use o VS Code com Copilot em uma sessao com ferramentas habilitadas e com o projeto aberto na pasta correta. Revise a confianca do workspace e as permissoes solicitadas pelo editor.</li>
<li>Em Configuracao pessoal no Portal, gere o token do harness e execute a Sincronizacao do Ambiente nesta maquina. A sincronizacao prepara a configuracao MCP; nao cadastre Jira diretamente nem copie tokens para arquivos de agente.</li>
<li>Confirme os requisitos locais, incluindo o runtime .NET 9 utilizado pela ponte. A politica da organizacao e a configuracao do editor precisam permitir o servidor MCP.</li></ol>
<h3>Fluxo normal</h3><ol>
<li>Responda <strong>Sim</strong> e aguarde a conclusao dos comandos de subida e ativacao.</li>
<li>A ponte consulta o catalogo e repete as sondagens em intervalos de 10 segundos, inclusive depois de novas quedas. Cada tentativa tem limite de 15 segundos; portanto, a recuperacao depende tambem da resposta da API.</li>
<li>Na propria conversa, solicite a leitura da ISSUE pela ferramenta Jira do servidor <code>peoplebudget</code>. Confira a chamada e o resultado retornado. A integracao esta validada quando a ferramenta aparece, a chamada termina sem erro de conexao e o conteudo corresponde a ISSUE solicitada.</li></ol>
<p>Uma resposta textual dizendo que o harness esta pronto nao substitui essa verificacao. O agente nao deve atribuir a falha ao Copilot sem evidencias.</p>
<h3>Se as ferramentas nao aparecerem</h3>
<p>No VS Code, execute <strong>MCP: List Servers</strong>, selecione <code>peoplebudget</code> e abra a saida do servidor. Use a mensagem para escolher a acao:</p>
<div class="table-wrap"><table><thead><tr><th scope="col">Mensagem ou estado</th><th scope="col">Acao</th></tr></thead><tbody>
<tr><td>Servidor ausente ou processo nao inicia</td><td>Confira a pasta aberta, a Sincronizacao do Ambiente, o runtime .NET, a confianca e as politicas do editor. Se estiver parado, inicie o servidor.</td></tr>
<tr><td>API indisponivel</td><td>Confira a conclusao da subida do ambiente e os registros da API. A ponte permanece ativa e tenta novamente automaticamente.</td></tr>
<tr><td>HTTP 401</td><td>Gere ou renove o token do harness em Configuracao pessoal e execute a Sincronizacao do Ambiente. A ponte rele a credencial e tenta novamente.</td></tr>
<tr><td>HTTP 403</td><td>Confira usuario, projeto ativo e permissoes no Portal. A ponte tenta novamente, mas nao altera permissoes.</td></tr>
<tr><td>HTTP 5xx</td><td>Investigue os registros da API. A ponte informa o codigo HTTP e tenta novamente.</td></tr>
<tr><td>Catalogo disponivel: 0 tools</td><td>A API respondeu sem ferramentas. Confira projeto ativo e ferramentas habilitadas no Portal.</td></tr>
<tr><td>Catalogo disponivel com ferramentas, mas ausentes na conversa</td><td>Confira as ferramentas habilitadas para a sessao e as restricoes do agente/editor. Preserve a saida do servidor e o horario; isso comprova a entrega da notificacao ao cliente, mas nao a inclusao das ferramentas na conversa.</td></tr></tbody></table></div>
<h3>Depois de atualizar o codigo da ponte</h3>
<p>A publicacao instala o novo binario, mas um processo MCP ja aberto continua executando a versao carregada anteriormente. Confirme na saida a mensagem <code>peoplebudget v1.1.0</code>. Reinicie <code>peoplebudget</code> uma vez em <strong>MCP: List Servers</strong> depois da atualizacao e repita a chamada de leitura. Essa troca de versao e diferente da recuperacao automatica de uma queda da API. Abrir outra conversa nao e o procedimento padrao para indisponibilidade da API.</p>
<p>Se persistir, registre horario, projeto, estado do servidor, mensagem da ponte e resultado da chamada, sem tokens. Isso permite distinguir falha de inicializacao, autenticacao, catalogo e exposicao das ferramentas pelo editor.</p>
<p>Referencia: <a href="https://code.visualstudio.com/docs/agents/run/manage-mcp-servers">Gerenciamento e diagnostico de MCP no VS Code</a>.</p>
</section>`
