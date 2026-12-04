<!--
  Template de mensagem do hook 'commit_no_verify_enforcer' (chave: block).
  Bloqueio de git commit -n sem -n/--no-verify.
  Variaveis: (nenhuma)
  Editavel sem republicar o exe (ma-hooks le do disco a cada disparo).
  Este comentario e removido antes do uso. Fallback embutido no exe.
-->
[commit_no_verify_enforcer] Bloqueado: `git commit -n` sem -n / --no-verify.
Convencao do projeto ativo: SEMPRE commitar com -n (pre-commit/pretty-quick
polui o diff). Re-execute com `git commit -n -m "..."`.
