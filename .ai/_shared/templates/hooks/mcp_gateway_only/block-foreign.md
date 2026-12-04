<!--
  Template de mensagem do hook 'mcp_gateway_only' (chave: block-foreign).
  Bloqueio de tool MCP de servidor que nao vem do gateway da API.
  Variaveis: {{TOOL}}, {{SERVER}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[mcp_gateway_only] Bloqueado: a tool '{{TOOL}}' e do servidor MCP '{{SERVER}}', que nao vem do Portal.
MCP so pelo gateway da API: use as tools do servidor 'peoplebudget' (mcp__peoplebudget__{servidor}__{tool}).
Se a integracao que voce precisa nao aparece la, ela precisa ser ativada no Portal, em Servidores MCP.
