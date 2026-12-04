<!--
  Template de mensagem do hook 'agent_definition_validator' (chave: warn-agent-trio).
  Aviso de agente sem trio instructions/guardrails.
  Variaveis: {{AGENT_FILE}}, {{MISSING}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[agent_definition_validator] Agente '{{AGENT_FILE}}' sem o trio completo. Faltam:
{{MISSING}}
Crie instructions/ e guardrails/ do papel para o bootstrap nao quebrar.
