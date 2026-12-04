<!--
  Template de mensagem do hook 'model_call_budget' (chave: block).
  Chamada de modelo recusada no BeforeModel (Gemini) por passar do teto por prompt.
  Variaveis: {{CALLS}} = numero desta chamada; {{LIMIT}} = teto por prompt.
  Este comentario e removido antes do uso.
-->
[model_call_budget] Chamada de modelo {{CALLS}} recusada: o teto e {{LIMIT}} por prompt.
O agente entrou em loop ou a tarefa e grande demais para um prompt so. Divida o pedido, ou
ajuste o teto em PEOPLEBUDGET_MAX_MODEL_CALLS_PER_PROMPT se o volume for esperado.
