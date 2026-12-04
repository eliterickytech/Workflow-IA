<!--
  Template de mensagem do hook 'secret_scan' (chave: warn-findings).
  Aviso de potencial vazamento de secret.
  Variaveis: {{FILE_PATH}}, {{FINDINGS}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[secret_scan] '{{FILE_PATH}}': o trecho escrito tem potencial vazamento:
{{FINDINGS}}
Revise antes de commit. Use User Secrets / KeyVault / variavel de ambiente.
