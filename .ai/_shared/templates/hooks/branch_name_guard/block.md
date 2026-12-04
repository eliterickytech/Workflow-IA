<!--
  Template de mensagem do hook 'branch_name_guard' (chave: block).
  Bloqueio de branch fora da convencao (branch = ISSUE ativa).
  Variaveis: {{BRANCH}}, {{ISSUE}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[branch_name_guard] Bloqueado: branch '{{BRANCH}}' nao bate com a ISSUE ativa '{{ISSUE}}'.
Convencao do projeto: branch e exatamente o codigo da ISSUE (sem -dev, sem feature/).
Comando correto: git checkout -b {{ISSUE}}
