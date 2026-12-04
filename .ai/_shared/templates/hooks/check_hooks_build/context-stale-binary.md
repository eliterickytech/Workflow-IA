<!--
  check_hooks_build :: context-stale-binary
  SessionStart: o ma-hooks.dll publicado e mais antigo que o fonte dos hooks.
  Vars: {{BINARY_AT}} data do binario · {{SOURCE_AT}} data do fonte mais recente
-->
AVISO: o ma-hooks.dll em uso esta DEFASADO em relacao ao codigo dos hooks.
  binario publicado em: {{BINARY_AT}}
  fonte mais recente:   {{SOURCE_AT}}
Os guardrails desta sessao rodam a versao ANTIGA — comportamento e mensagens
podem divergir do codigo atual. Republique com:
  dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- publish
