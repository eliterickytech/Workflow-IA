<!--
  Template de mensagem do hook 'prettier_pollution_detector' (chave: warn-pollution).
  Aviso de arquivos fora do escopo apos merge.
  Variaveis: {{REPO_NAME}}, {{COUNT}}, {{ISSUE}}, {{SAMPLE}}, {{OUT_DIR}}
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[prettier_pollution_detector] Apos merge em {{REPO_NAME}}: {{COUNT}} arquivo(s) modificados FORA do escopo declarado em {{OUT_DIR}}/{{ISSUE}}/tecnico.md.
Possivel poluicao do pretty-quick. Considere reverter:
  {{SAMPLE}}
Use: git checkout origin/dev -- <arquivo>
